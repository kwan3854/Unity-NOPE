## Benchmark regression, Unity 6000.0.85f2 Mono player (mono) — A/A run

`Unity 6000.0.85f2 Mono player (Mono), stripping Disabled, incremental GC; Linux 7.0 Ubuntu 26.04 64bit X64; AMD EPYC 9V45 96-Core Processor (4 cores), GitHub-hosted ubuntu26 20261207.23.1; candidate v1.6.0 (55ad50b07d69), 6cd46998fcc7; baseline v1.6.0 (55ad50b07d69); 3 passes; checksums against CoreCLR .NET 9.0.23 (net9.0), A/A (the baseline in both roles)`

### Blocking gates: passed

Both players ran baseline.json's catalogue, built as the mono configuration with optimized code; every checksum of every process equals CoreCLR's.

### Checksums and allocation

Checksums must equal the CoreCLR run's (blocking). Allocation is advisory (B-6): collections and heap growth over 256,000 operations after a full collection; heap growth comes in blocks, so up to 8192 B counts as 0.

| Scenario | | Checksum | Zero-alloc (CoreCLR) | v1.6.0 | Candidate |
|---|---|---|:---:|---:|---:|
| S1.100 | Result<int, enum>: Map, Bind, Ensure, Tap, Match; 100% success | = CoreCLR 20968250 | yes | 0 B | 0 B |
| S1.90 | Result<int, enum>: Map, Bind, Ensure, Tap, Match; 90% success | = CoreCLR 18589150 | yes | 0 B | 0 B |
| S1.50 | Result<int, enum>: Map, Bind, Ensure, Tap, Match; 50% success | = CoreCLR 8976750 | yes | 0 B | 0 B |
| S2 | Result<class, string>: lookup, Ensure, Map, Bind, Match | = CoreCLR 84810 | yes | 0 B | 0 B |
| S3 | Result<48-byte struct, enum>: Ensure, Map, Bind, Match | = CoreCLR 294213 | yes | 0 B | 0 B |
| S4 | Lambdas that capture per-call state (closures) | = CoreCLR 2565568 |  | 413 collection(s) | 414 collection(s) |
| S5 | MapSafe, nothing thrown | = CoreCLR 5509 |  | 220 collection(s) | 219 collection(s) |
| S6.tuple | CombineValues of 3 results (tuple) | = CoreCLR 1354088 | yes | 0 B | 0 B |
| S6.params | CombineValues of 6 results (params array) | = CoreCLR 904346 |  | 282 collection(s) | 281 collection(s) |
| S7 | Maybe: TryFind, Where, Map, GetValueOrDefault; 5% misses | = CoreCLR 89800 | yes | 0 B | 0 B |
| M1.int | Many call sites: 16 Result<int, enum> pipelines, distinct lambdas | = CoreCLR 17386062 | yes | 0 B | 0 B |
| M2.class | Many call sites: 16 Result<class, string> pipelines, distinct lambdas | = CoreCLR 2635508 | yes | 0 B | 0 B |
| F1 | Failure-heavy: 75% fail; MapError, OrElse, Ensure, MapError, OrElse | = CoreCLR 60895 | yes | 0 B | 0 B |
| L1 | Long chain: 13 steps on Result<int, enum> | = CoreCLR 10662627 | yes | 0 B | 0 B |
| C1 | Conversions: Maybe to Result to Maybe to Result | = CoreCLR 83960 | yes | 0 B | 0 B |
| A1 | Async pipeline, source already completed | = CoreCLR 43254500 | yes | 0 B | 0 B |
| A2 | Async pipeline, source pending | = CoreCLR 43254500 | yes | 0 B | 0 B |
| A3 | Async pipeline, one real await mid-chain | = CoreCLR 14396900 | yes | 0 B | 0 B |
| A4 | Async MapSafe, source completed | = CoreCLR 5509 |  | 219 collection(s) | 219 collection(s) |
| X1 | MapSafe, every call throws (reported separately) | = CoreCLR -400 |  | 17 collection(s) | 18 collection(s) |

### Time (advisory)

Candidate/baseline time per pipeline, B-4's statistic: each ratio is the geometric mean over the two variant orders; the statistic is the worse of the two scenario orders. A row is marked when it is slower than its bound (10%, or a declared worst case's player_bound). The gate is advisory: no noise floor is measured for mono (results/players/noise-floor.json).

| Scenario | Baseline ns | Candidate ns | Catalogue order | Reversed order | Statistic | Bound | Δ ns |
|---|---:|---:|---:|---:|---:|---:|---:|
| S1.100 | 69.47 | 70.90 | 1.021 | 0.947 | 1.021 | 1.10 | +1.43 |
| S1.90 | 69.23 | 70.15 | 1.013 | 0.948 | 1.013 | 1.10 | +0.92 |
| S1.50 | 67.84 | 69.59 | 1.026 | 0.978 | 1.026 | 1.10 | +1.75 |
| S2 | 163.00 | 164.75 | 1.011 | 0.952 | 1.011 | 1.10 | +1.75 |
| S3 | 91.10 | 92.54 | 1.016 | 0.962 | 1.016 | 1.10 | +1.43 |
| S4 | 404.63 | 413.91 | 1.023 | 0.979 | 1.023 | 1.10 | +9.28 |
| S5 | 183.78 | 184.88 | 1.006 | 0.982 | 1.006 | 1.10 | +1.09 |
| S6.tuple | 69.36 | 69.43 | 1.001 | 0.958 | 1.001 | 1.10 | +0.07 |
| S6.params | 344.31 | 357.91 | 1.039 | 0.994 | 1.039 | 1.10 | +13.60 |
| S7 | 58.70 | 59.92 | 1.021 | 0.975 | 1.021 | 1.10 | +1.22 |
| M1.int | 90.52 | 93.32 | 1.031 | 0.977 | 1.031 | 1.10 | +2.80 |
| M2.class | 282.62 | 280.87 | 0.994 | 0.985 | 0.994 | 1.10 | -1.75 |
| F1 | 131.09 | 133.01 | 1.015 | 0.947 | 1.015 | 1.10 | +1.92 |
| L1 | 215.39 | 217.58 | 1.010 | 0.959 | 1.010 | 1.10 | +2.20 |
| C1 | 146.16 | 146.59 | 1.003 | 0.974 | 1.003 | 1.10 | +0.42 |
| A1 | 266.04 | 271.42 | 1.020 | 0.969 | 1.020 | 1.10 | +5.38 |
| A2 | 827.01 | 834.39 | 1.009 | 0.969 | 1.009 | 1.10 | +7.38 |
| A3 | 659.88 | 673.43 | 1.021 | 0.978 | 1.021 | 1.10 | +13.54 |
| A4 | 365.96 | 377.13 | 1.031 | 0.947 | 1.031 | 1.10 | +11.17 |
| calibration (no library code) | 1.36 | 1.39 | 1.019 | 0.966 | 1.019 | | +0.03 |

Marked slower: none. X1 (exceptional) has a checksum and no time in the players: its cost is the exception's (B-1).

