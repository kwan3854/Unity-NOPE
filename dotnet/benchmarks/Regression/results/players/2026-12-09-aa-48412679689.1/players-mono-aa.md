## Benchmark regression, Unity 6000.0.85f2 Mono player (mono) — A/A run

`Unity 6000.0.85f2 Mono player (Mono), stripping Disabled, incremental GC; Linux 7.0 Ubuntu 26.04 64bit X64; AMD EPYC 9V45 96-Core Processor (4 cores), GitHub-hosted ubuntu26 20261129.15.1; candidate v1.6.0 (55ad50b07d69), 6cd46998fcc7; baseline v1.6.0 (55ad50b07d69); 3 passes; checksums against CoreCLR .NET 9.0.23 (net9.0), A/A (the baseline in both roles)`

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
| S4 | Lambdas that capture per-call state (closures) | = CoreCLR 2565568 |  | 413 collection(s) | 415 collection(s) |
| S5 | MapSafe, nothing thrown | = CoreCLR 5509 |  | 218 collection(s) | 219 collection(s) |
| S6.tuple | CombineValues of 3 results (tuple) | = CoreCLR 1354088 | yes | 0 B | 0 B |
| S6.params | CombineValues of 6 results (params array) | = CoreCLR 904346 |  | 281 collection(s) | 280 collection(s) |
| S7 | Maybe: TryFind, Where, Map, GetValueOrDefault; 5% misses | = CoreCLR 89800 | yes | 0 B | 0 B |
| M1.int | Many call sites: 16 Result<int, enum> pipelines, distinct lambdas | = CoreCLR 17386062 | yes | 0 B | 0 B |
| M2.class | Many call sites: 16 Result<class, string> pipelines, distinct lambdas | = CoreCLR 2635508 | yes | 0 B | 0 B |
| F1 | Failure-heavy: 75% fail; MapError, OrElse, Ensure, MapError, OrElse | = CoreCLR 60895 | yes | 0 B | 0 B |
| L1 | Long chain: 13 steps on Result<int, enum> | = CoreCLR 10662627 | yes | 0 B | 0 B |
| C1 | Conversions: Maybe to Result to Maybe to Result | = CoreCLR 83960 | yes | 0 B | 0 B |
| A1 | Async pipeline, source already completed | = CoreCLR 43254500 | yes | 0 B | 0 B |
| A2 | Async pipeline, source pending | = CoreCLR 43254500 | yes | 0 B | 0 B |
| A3 | Async pipeline, one real await mid-chain | = CoreCLR 14396900 | yes | 0 B | 0 B |
| A4 | Async MapSafe, source completed | = CoreCLR 5509 |  | 218 collection(s) | 219 collection(s) |
| X1 | MapSafe, every call throws (reported separately) | = CoreCLR -400 |  | 18 collection(s) | 18 collection(s) |

### Time (advisory)

Candidate/baseline time per pipeline, B-4's statistic: each ratio is the geometric mean over the two variant orders; the statistic is the worse of the two scenario orders. A row is marked when it is slower than its bound (10%, or a declared worst case's player_bound). The gate is advisory: no noise floor is measured for mono (results/players/noise-floor.json).

| Scenario | Baseline ns | Candidate ns | Catalogue order | Reversed order | Statistic | Bound | Δ ns |
|---|---:|---:|---:|---:|---:|---:|---:|
| S1.100 | 74.99 | 74.68 | 0.996 | 0.990 | 0.996 | 1.10 | -0.31 |
| S1.90 | 74.27 | 74.58 | 1.004 | 0.985 | 1.004 | 1.10 | +0.31 |
| S1.50 | 71.04 | 73.46 | 1.034 | 0.938 | 1.034 | 1.10 | +2.42 |
| S2 | 175.62 | 175.41 | 0.991 | 0.999 | 0.999 | 1.10 | -0.21 |
| S3 | 97.75 | 97.59 | 0.998 | 0.996 | 0.998 | 1.10 | -0.16 |
| S4 | 426.35 | 426.45 | 0.984 | 1.000 | 1.000 | 1.10 | +0.10 |
| S5 | 203.54 | 201.98 | 0.988 | 0.992 | 0.992 | 1.10 | -1.55 |
| S6.tuple | 72.06 | 74.27 | 1.031 | 1.000 | 1.031 | 1.10 | +2.21 |
| S6.params | 388.28 | 395.25 | 0.987 | 1.018 | 1.018 | 1.10 | +6.97 |
| S7 | 64.18 | 64.19 | 0.989 | 1.000 | 1.000 | 1.10 | +0.01 |
| M1.int | 98.88 | 100.50 | 1.002 | 1.016 | 1.016 | 1.10 | +1.62 |
| M2.class | 301.96 | 300.78 | 0.977 | 0.996 | 0.996 | 1.10 | -1.18 |
| F1 | 144.04 | 143.51 | 0.990 | 0.996 | 0.996 | 1.10 | -0.53 |
| L1 | 231.91 | 232.22 | 0.953 | 1.001 | 1.001 | 1.10 | +0.31 |
| C1 | 155.38 | 152.78 | 0.934 | 0.983 | 0.983 | 1.10 | -2.60 |
| A1 | 282.25 | 291.97 | 0.950 | 1.034 | 1.034 | 1.10 | +9.72 |
| A2 | 889.80 | 888.80 | 0.984 | 0.999 | 0.999 | 1.10 | -1.00 |
| A3 | 729.94 | 717.43 | 0.977 | 0.983 | 0.983 | 1.10 | -12.52 |
| A4 | 403.56 | 401.20 | 0.967 | 0.994 | 0.994 | 1.10 | -2.36 |
| calibration (no library code) | 1.48 | 1.48 | 0.990 | 1.001 | 1.001 | | +0.00 |

Marked slower: none. X1 (exceptional) has a checksum and no time in the players: its cost is the exception's (B-1).

