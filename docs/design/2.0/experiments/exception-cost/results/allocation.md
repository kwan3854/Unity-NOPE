# Bytes allocated per operation, every target (correctness runs, not a timing)

Written by `smoke.sh` from `correctness-<target>.md`. Measured in macOS arm64 release players on an Apple M4 Max (the machine line of each correctness file). Allocation does not depend on machine load. CoreCLR counts `GC.GetAllocatedBytesForCurrentThread`; Mono and IL2CPP count managed heap growth with the GC disabled (Boehm block granularity, so values below about 16 B are noise).

- `6000.0.85f2-mono`: Runtime: Mono 6.13.0 (explicit/31fc4219); scripting backend Mono; Debug.isDebugBuild = False; Allocation probe: managed heap growth with the GC disabled (GC.GetTotalMemory; Boehm block granularity, so small values are approximate)
- `6000.0.85f2-mono-nopdb`: Runtime: Mono 6.13.0 (explicit/31fc4219); scripting backend Mono; Debug.isDebugBuild = False; Allocation probe: managed heap growth with the GC disabled (GC.GetTotalMemory; Boehm block granularity, so small values are approximate)
- `6000.0.85f2-il2cpp-speed`: Runtime: Mono Unity IL2CPP (Dec  8 2026 22:38:49); scripting backend IL2CPP; Debug.isDebugBuild = False; Allocation probe: managed heap growth with the GC disabled (GC.GetTotalMemory; Boehm block granularity, so small values are approximate)
- `6000.0.85f2-il2cpp-size`: Runtime: Mono Unity IL2CPP (Dec  8 2026 22:38:49); scripting backend IL2CPP; Debug.isDebugBuild = False; Allocation probe: managed heap growth with the GC disabled (GC.GetTotalMemory; Boehm block granularity, so small values are approximate)
- `7000.0.0a23-il2cpp-speed`: Runtime: .NET 10.0.10-dev; scripting backend IL2CPP; Debug.isDebugBuild = False; Allocation probe: managed heap growth with the GC disabled (GC.GetTotalMemory; Boehm block granularity, so small values are approximate)
- `7000.0.0a23-coreclr`: Runtime: .NET 10.0.10-dev; scripting backend CoreCLR; Debug.isDebugBuild = False; Allocation probe: GC.GetAllocatedBytesForCurrentThread

| Family | Row | d or n | What | 6000.0.85f2-mono | 6000.0.85f2-mono-nopdb | 6000.0.85f2-il2cpp-speed | 6000.0.85f2-il2cpp-size | 7000.0.0a23-il2cpp-speed | 7000.0.0a23-coreclr |
|---|---|---:|---|---:|---:|---:|---:|---:|---:|
| sync | S1 | 1 | success, plain int return | 0 | 0 | 0 | 0 | 0 | 0 |
| sync | S1 | 4 | success, plain int return | 0 | 0 | 0 | 0 | 0 | 0 |
| sync | S1 | 16 | success, plain int return | 0 | 0 | 0 | 0 | 0 | 0 |
| sync | S2 | 1 | success, struct result checked per level | 0 | 0 | 0 | 0 | 0 | 0 |
| sync | S2 | 4 | success, struct result checked per level | 0 | 0 | 0 | 0 | 0 | 0 |
| sync | S2 | 16 | success, struct result checked per level | 0 | 0 | 0 | 0 | 0 | 0 |
| sync | S3 | 1 | success, try/catch per level, nothing thrown | 0 | 0 | 0 | 0 | 0 | 0 |
| sync | S3 | 4 | success, try/catch per level, nothing thrown | 0 | 0 | 0 | 0 | 0 | 0 |
| sync | S3 | 16 | success, try/catch per level, nothing thrown | 0 | 0 | 0 | 0 | 0 | 0 |
| sync | S4 | 1 | failure as struct result, checked per level | 0 | 0 | 0 | 0 | 0 | 0 |
| sync | S4 | 4 | failure as struct result, checked per level | 0 | 0 | 0 | 0 | 0 | 0 |
| sync | S4 | 16 | failure as struct result, checked per level | 0 | 0 | 0 | 0 | 0 | 0 |
| sync | S5 | 1 | throw new, caught once at the top | 341 | 344 | 376 | 380 | 320 | 296 |
| sync | S5 | 4 | throw new, caught once at the top | 416 | 407 | 408 | 412 | 344 | 760 |
| sync | S5 | 16 | throw new, caught once at the top | 704 | 696 | 608 | 612 | 552 | 2376 |
| sync | S6 | 1 | throw new, catch + throw; per level | 406 | 410 | 376 | 380 | 320 | 296 |
| sync | S6 | 4 | throw new, catch + throw; per level | 828 | 816 | 408 | 412 | 344 | 760 |
| sync | S6 | 16 | throw new, catch + throw; per level | 4824 | 4816 | 608 | 612 | 552 | 2376 |
| sync | S7 | 1 | throw a pre-allocated instance, caught at the top | 93 | 92 | 152 | 152 | 156 | 176 |
| sync | S7 | 4 | throw a pre-allocated instance, caught at the top | 155 | 159 | 184 | 184 | 180 | 640 |
| sync | S7 | 16 | throw a pre-allocated instance, caught at the top | 452 | 444 | 384 | 384 | 388 | 2256 |
| sync | S8 | 1 | throw new, try/finally per level | 348 | 352 | 376 | 380 | 320 | 296 |
| sync | S8 | 4 | throw new, try/finally per level | 410 | 408 | 408 | 412 | 344 | 760 |
| sync | S8 | 16 | throw new, try/finally per level | 704 | 696 | 604 | 608 | 548 | 2376 |
| sync | S5b | 1 | S5 with 64 extra frames below the catching frame | 339 | 346 | 1856 | 1860 | 1524 | 296 |
| sync | S5n | 16 | S5 with Application.SetStackTraceLogType(all, None) | 700 | 692 | 604 | 608 | 548 | 2376 |
| sync | X1 | 4 | ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw) | 2304 | 620 | 900 | 899 | 940 | 352 |
| sync | X1 | 16 | ExceptionDispatchInfo.Capture of an exception thrown through d frames (no throw) | 7456 | 1652 | 1961 | 1956 | 2212 | 1120 |
| UniTask | A1 | 2 | success, completed synchronously | 0 | 0 | 0 | 0 | 0 | 0 |
| UniTask | A1 | 3 | success, completed synchronously | 0 | 0 | 0 | 0 | 0 | 0 |
| UniTask | A1 | 5 | success, completed synchronously | 0 | 0 | 0 | 0 | 0 | 0 |
| UniTask | A2 | 2 | success, innermost suspends once (Gate) | 0 | 0 | 1 | 2 | 20 | 0 |
| UniTask | A2 | 3 | success, innermost suspends once (Gate) | 0 | 0 | 5 | 0 | 2 | 0 |
| UniTask | A2 | 5 | success, innermost suspends once (Gate) | 0 | 0 | 0 | 0 | 0 | 0 |
| UniTask | A3 | 2 | OCE: ThrowIfCancellationRequested, synchronous | 1108 | 1100 | 1312 | 1376 | 1060 | 960 |
| UniTask | A3 | 3 | OCE: ThrowIfCancellationRequested, synchronous | 1476 | 1452 | 1828 | 1928 | 1452 | 1288 |
| UniTask | A3 | 5 | OCE: ThrowIfCancellationRequested, synchronous | 2192 | 2176 | 2964 | 3220 | 2300 | 1944 |
| UniTask | A4 | 2 | OCE after one suspension (Gate TrySetCanceled) | 496 | 484 | 780 | 916 | 728 | 656 |
| UniTask | A4 | 3 | OCE after one suspension (Gate TrySetCanceled) | 592 | 588 | 1036 | 1240 | 980 | 832 |
| UniTask | A4 | 5 | OCE after one suspension (Gate TrySetCanceled) | 792 | 776 | 1652 | 2052 | 1604 | 1184 |
| UniTask | A5s | 2 | cancel as value: SuppressCancellationThrow, synchronous | 64 | 64 | 64 | 64 | 64 | 48 |
| UniTask | A5s | 3 | cancel as value: SuppressCancellationThrow, synchronous | 64 | 64 | 64 | 64 | 64 | 48 |
| UniTask | A5s | 5 | cancel as value: SuppressCancellationThrow, synchronous | 64 | 64 | 64 | 64 | 64 | 48 |
| UniTask | A5p | 2 | cancel as value: SuppressCancellationThrow after suspension | 256 | 254 | 268 | 257 | 196 | 152 |
| UniTask | A5p | 3 | cancel as value: SuppressCancellationThrow after suspension | 248 | 253 | 259 | 255 | 195 | 152 |
| UniTask | A5p | 5 | cancel as value: SuppressCancellationThrow after suspension | 249 | 250 | 258 | 253 | 196 | 152 |
| UniTask | A6v | 2 | failure as struct result, synchronous | 0 | 0 | 0 | 0 | 0 | 0 |
| UniTask | A6v | 3 | failure as struct result, synchronous | 0 | 0 | 0 | 0 | 0 | 0 |
| UniTask | A6v | 5 | failure as struct result, synchronous | 0 | 0 | 0 | 0 | 0 | 0 |
| UniTask | A6t | 2 | failure thrown (InvalidOperationException), synchronous | 2324 | 1456 | 2576 | 3024 | 2352 | 1176 |
| UniTask | A6t | 3 | failure thrown (InvalidOperationException), synchronous | 3556 | 2148 | 4120 | 5036 | 3852 | 2112 |
| UniTask | A6t | 5 | failure thrown (InvalidOperationException), synchronous | 6036 | 3556 | 7864 | 9956 | 7520 | 3392 |
| Task | A1 | 2 | success, completed synchronously | 193 | 192 | 257 | 256 | 193 | 143 |
| Task | A1 | 3 | success, completed synchronously | 288 | 287 | 385 | 383 | 290 | 214 |
| Task | A1 | 5 | success, completed synchronously | 477 | 477 | 639 | 636 | 484 | 358 |
| Task | A3 | 2 | OCE: ThrowIfCancellationRequested, synchronous | 3232 | 2552 | 3544 | 3532 | 3992 | 1680 |
| Task | A3 | 3 | OCE: ThrowIfCancellationRequested, synchronous | 4808 | 3796 | 5708 | 5696 | 6800 | 2784 |
| Task | A3 | 5 | OCE: ThrowIfCancellationRequested, synchronous | 8004 | 6308 | 11012 | 11004 | 14452 | 5464 |
| Task | A6t | 2 | failure thrown (InvalidOperationException), synchronous | 3244 | 2560 | 3588 | 3580 | 3876 | 1640 |
| Task | A6t | 3 | failure thrown (InvalidOperationException), synchronous | 4968 | 3956 | 5808 | 5800 | 6700 | 2808 |
| Task | A6t | 5 | failure thrown (InvalidOperationException), synchronous | 8448 | 6760 | 11188 | 11180 | 14264 | 4552 |
| Awaitable | A1 | 2 | success, completed synchronously | 0 | 0 | 0 | 0 | 0 | 0 |
| Awaitable | A1 | 3 | success, completed synchronously | 0 | 0 | 0 | 0 | 0 | 0 |
| Awaitable | A1 | 5 | success, completed synchronously | 0 | 0 | 0 | 0 | 0 | 0 |
| Awaitable | A3 | 2 | OCE: ThrowIfCancellationRequested, synchronous | 3024 | 1784 | 2920 | 3340 | 2840 | 1280 |
| Awaitable | A3 | 3 | OCE: ThrowIfCancellationRequested, synchronous | 4732 | 2580 | 4780 | 5604 | 4792 | 2184 |
| Awaitable | A3 | 5 | OCE: ThrowIfCancellationRequested, synchronous | 8184 | 4232 | 9472 | 11420 | 9972 | 4464 |
