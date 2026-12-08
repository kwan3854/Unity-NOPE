# Player cost per call (merged over runs)

Cells: ns per call, minimum of the per-run minima / median of the per-run medians; B = bytes per call
(minimum over runs). Each run: 7 interleaved passes after 3 warm-up rounds.

- `u6-il2cpp-rel`: unity 6000.0.85f2, Mono Unity IL2CPP (Dec  8 2026 22:38:49), backend IL2CPP, isDebugBuild False, default stackTraceLogType.Error ScriptOnly
- `u6-il2cpp-dev`: unity 6000.0.85f2, Mono Unity IL2CPP (Dec  8 2026 22:38:49), backend IL2CPP, isDebugBuild True, default stackTraceLogType.Error ScriptOnly
- `u7-coreclr-rel`: unity 7000.0.0a23, .NET 10.0.10-dev, backend CoreCLR, isDebugBuild False, default stackTraceLogType.Error ScriptOnly
- `u7-coreclr-dev`: unity 7000.0.0a23, .NET 10.0.10-dev, backend CoreCLR, isDebugBuild True, default stackTraceLogType.Error ScriptOnly
- `u7-il2cpp-rel`: unity 7000.0.0a23, .NET 10.0.10-dev, backend IL2CPP, isDebugBuild False, default stackTraceLogType.Error ScriptOnly

Runs per player and case: 3.

### Capture (g)

| setting | case | u6-il2cpp-rel | u6-il2cpp-dev | u7-coreclr-rel | u7-coreclr-dev | u7-il2cpp-rel |
|---|---|---|---|---|---|---|
| capture | g1 New + [Caller*] attributes | 44.6 / 423.9, 63.5 B | 45.2 / 52.4, 63.3 B | 4.0 / 5.5, 56.0 B | 17.2 / 21.0, 56.0 B | 30.0 / 34.0, 63.5 B |
| capture | g2 new StackTrace(1, true), first frame | 2,702 / 6,349, 790.5 B | 2,927 / 12,284, 786.4 B | 4,021 / 16,540, 9,132 B | 4,450 / 5,914, 9,132 B | 2,721 / 4,415, 706.6 B |
| capture | g3 new StackTrace(1, true).ToString() | 40,428 / 112,804, 8,253 B | 15,189 / 100,181, 8,249 B | 9,041 / 36,140, 13,213 B | 9,538 / 61,868, 13,213 B | 8,991 / 39,183, 3,797 B |
| capture | g4 throw + catch at creation | 160,758 / 338,685, 9,423 B | 26,532 / 120,942, 9,413 B | 3,730 / 4,173, 2,216 B | 3,988 / 4,784, 2,216 B | 11,554 / 47,273, 5,366 B |
| capture | g5 StackTraceUtility.ExtractStackTrace() | 7,518 / 98,905, 3,586 B | 7,771 / 48,634, 3,578 B | 5,235 / 12,548, 10,969 B | 5,937 / 20,754, 10,969 B | 6,510 / 65,652, 3,738 B |

### Log call

| setting | case | u6-il2cpp-rel | u6-il2cpp-dev | u7-coreclr-rel | u7-coreclr-dev | u7-il2cpp-rel |
|---|---|---|---|---|---|---|
| default | a Debug.LogError(msg, ctx) via library | 19,942 / 98,417, 4,895 B | 17,680 / 28,795, 4,895 B | 1,738 / 2,841, 160.0 B | 13,614 / 27,681, 12,648 B | 14,128 / 15,662, 4,874 B |
| default | b [HideInCallstack] library method | 16,448 / 36,022, 4,936 B | 18,160 / 25,161, 4,895 B | 1,697 / 3,111, 160.0 B | 13,974 / 18,328, 12,664 B | 13,860 / 28,752, 4,874 B |
| default | d LogOption.NoStacktrace + synthetic frame | 3,578 / 4,380, 553.0 B | 4,069 / 5,615, 553.0 B | 1,942 / 4,730, 560.0 B | 3,288 / 3,722, 560.0 B | 2,770 / 3,804, 512.0 B |
| default | f LogException(synthetic trace) | 17,451 / 23,178, 5,345 B | 17,260 / 54,560, 5,304 B | 11,360 / 35,092, 15,536 B | 15,518 / 57,690, 15,536 B | 14,825 / 17,267, 5,714 B |
| default | s LogIfFailed(error, ctx) [HideInCallstack] | 22,241 / 44,880, 6,287 B | 20,956 / 67,900, 6,246 B | 2,313 / 6,020, 1,296 B | 16,724 / 23,694, 13,832 B | 16,436 / 19,918, 6,226 B |
| StackTraceLogType.None | a Debug.LogError(msg, ctx) via library | 2,808 / 4,174, 163.8 B | 2,794 / 4,043, 184.3 B | 1,666 / 4,356, 160.0 B | 2,712 / 3,215, 160.0 B | 2,386 / 2,762, 81.9 B |
| StackTraceLogType.None | b [HideInCallstack] library method | 2,566 / 3,178, 163.8 B | 2,772 / 3,254, 184.3 B | 1,678 / 3,252, 160.0 B | 2,574 / 3,788, 160.0 B | 2,362 / 2,646, 81.9 B |
| StackTraceLogType.None | d LogOption.NoStacktrace + synthetic frame | 3,604 / 4,478, 553.0 B | 4,362 / 5,172, 553.0 B | 1,954 / 4,142, 560.0 B | 3,068 / 4,868, 560.0 B | 2,689 / 3,434, 512.0 B |
| StackTraceLogType.None | f LogException(synthetic trace) | 14,326 / 24,057, 4,751 B | 14,810 / 16,991, 4,710 B | 9,848 / 17,115, 14,936 B | 13,930 / 20,952, 14,936 B | 12,202 / 14,776, 5,140 B |
| StackTraceLogType.None | s LogIfFailed(error, ctx) [HideInCallstack] | 5,458 / 10,346, 1,475 B | 5,949 / 9,938, 1,495 B | 2,336 / 6,742, 1,296 B | 4,121 / 5,060, 1,296 B | 3,433 / 5,332, 1,454 B |
| logEnabled=false | a Debug.LogError(msg, ctx) via library | 4.5 / 5.0, 0.0 B | 4.5 / 5.0, 0.0 B | 4.5 / 6.5, 0.0 B | 6.5 / 8.5, 0.0 B | 4.0 / 4.5, 0.0 B |
| logEnabled=false | b [HideInCallstack] library method | 3.5 / 4.0, 0.0 B | 3.5 / 4.0, 0.0 B | 5.0 / 6.0, 0.0 B | 5.5 / 7.0, 0.0 B | 3.5 / 3.5, 0.0 B |
| logEnabled=false | d LogOption.NoStacktrace + synthetic frame | 60.0 / 64.5, 184.3 B | 66.0 / 471.0, 184.3 B | 20.5 / 25.5, 208.0 B | 50.5 / 54.0, 208.0 B | 47.0 / 60.5, 163.8 B |
| logEnabled=false | f LogException(synthetic trace) | 55.0 / 60.5, 184.3 B | 62.5 / 77.0, 163.8 B | 11.5 / 14.0, 128.0 B | 26.5 / 28.5, 128.0 B | 27.5 / 32.5, 163.8 B |
| logEnabled=false | s LogIfFailed(error, ctx) [HideInCallstack] | 440.0 / 502.0, 512.0 B | 437.0 / 557.0, 553.0 B | 43.5 / 52.0, 480.0 B | 79.0 / 85.0, 480.0 B | 100.0 / 163.0, 532.5 B |

