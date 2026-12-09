## Benchmark regression, Unity 6000.0.85f2 Mono player (mono)

`Unity 6000.0.85f2 Mono player (Mono), stripping Disabled, incremental GC; Linux 7.0 Ubuntu 26.04 64bit X64; AMD EPYC 9V74 80-Core Processor (4 cores), GitHub-hosted ubuntu26 20261129.15.1; candidate working tree, 6cd46998fcc7; baseline v1.6.0 (55ad50b07d69); 3 passes; checksums against CoreCLR .NET 9.0.23 (net9.0)`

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
| S4 | Lambdas that capture per-call state (closures) | = CoreCLR 2565568 |  | 414 collection(s) | 412 collection(s) |
| S5 | MapSafe, nothing thrown | = CoreCLR 5509 |  | 218 collection(s) | 219 collection(s) |
| S6.tuple | CombineValues of 3 results (tuple) | = CoreCLR 1354088 | yes | 0 B | 0 B |
| S6.params | CombineValues of 6 results (params array) | = CoreCLR 904346 |  | 281 collection(s) | 283 collection(s) |
| S7 | Maybe: TryFind, Where, Map, GetValueOrDefault; 5% misses | = CoreCLR 89800 | yes | 0 B | 0 B |
| M1.int | Many call sites: 16 Result<int, enum> pipelines, distinct lambdas | = CoreCLR 17386062 | yes | 0 B | 0 B |
| M2.class | Many call sites: 16 Result<class, string> pipelines, distinct lambdas | = CoreCLR 2635508 | yes | 0 B | 0 B |
| F1 | Failure-heavy: 75% fail; MapError, OrElse, Ensure, MapError, OrElse | = CoreCLR 60895 | yes | 0 B | 0 B |
| L1 | Long chain: 13 steps on Result<int, enum> | = CoreCLR 10662627 | yes | 0 B | 0 B |
| C1 | Conversions: Maybe to Result to Maybe to Result | = CoreCLR 83960 | yes | 0 B | 0 B |
| A1 | Async pipeline, source already completed | = CoreCLR 43254500 | yes | 0 B | 0 B |
| A2 | Async pipeline, source pending | = CoreCLR 43254500 | yes | 0 B | 0 B |
| A3 | Async pipeline, one real await mid-chain | = CoreCLR 14396900 | yes | 0 B | 0 B |
| A4 | Async MapSafe, source completed | = CoreCLR 5509 |  | 218 collection(s) | 218 collection(s) |
| X1 | MapSafe, every call throws (reported separately) | = CoreCLR -400 |  | 18 collection(s) | 18 collection(s) |

### Time (advisory)

Candidate/baseline time per pipeline, B-4's statistic: each ratio is the geometric mean over the two variant orders; the statistic is the worse of the two scenario orders. A row is marked when it is slower than its bound (10%, or a declared worst case's player_bound). The gate is advisory: no noise floor is measured for mono (results/players/noise-floor.json).

| Scenario | Baseline ns | Candidate ns | Catalogue order | Reversed order | Statistic | Bound | Δ ns |
|---|---:|---:|---:|---:|---:|---:|---:|
| S1.100 | 103.04 | 103.28 | 1.002 | 0.995 | 1.002 | 1.10 | +0.23 |
| S1.90 | 102.96 | 102.93 | 1.000 | 0.994 | 1.000 | 1.10 | -0.03 |
| S1.50 | 99.63 | 99.71 | 1.001 | 0.996 | 1.001 | 1.10 | +0.09 |
| S2 | 145.82 | 147.08 | 1.009 | 0.999 | 1.009 | 1.10 | +1.26 |
| S3 | 134.75 | 134.90 | 0.989 | 1.001 | 1.001 | 1.10 | +0.15 |
| S4 | 440.20 | 439.80 | 0.997 | 0.999 | 0.999 | 1.10 | -0.39 |
| S5 | 237.02 | 237.05 | 0.998 | 1.000 | 1.000 | 1.10 | +0.04 |
| S6.tuple | 93.94 | 94.26 | 1.001 | 1.003 | 1.003 | 1.10 | +0.32 |
| S6.params | 435.37 | 436.55 | 1.003 | 0.989 | 1.003 | 1.10 | +1.18 |
| S7 | 55.57 | 55.65 | 1.001 | 0.999 | 1.001 | 1.10 | +0.08 |
| M1.int | 121.25 | 121.41 | 0.987 | 1.001 | 1.001 | 1.10 | +0.17 |
| M2.class | 289.88 | 290.04 | 0.998 | 1.001 | 1.001 | 1.10 | +0.16 |
| F1 | 150.80 | 151.18 | 1.003 | 0.992 | 1.003 | 1.10 | +0.39 |
| L1 | 259.93 | 259.94 | 0.995 | 1.000 | 1.000 | 1.10 | +0.02 |
| C1 | 176.38 | 178.07 | 1.010 | 1.004 | 1.010 | 1.10 | +1.69 |
| A1 | 360.26 | 360.91 | 1.002 | 0.995 | 1.002 | 1.10 | +0.65 |
| A2 | 804.42 | 803.79 | 0.999 | 0.991 | 0.999 | 1.10 | -0.62 |
| A3 | 663.27 | 676.88 | 0.998 | 1.021 | 1.021 | 1.10 | +13.62 |
| A4 | 429.80 | 431.19 | 1.003 | 0.987 | 1.003 | 1.10 | +1.39 |
| calibration (no library code) | 1.63 | 1.63 | 1.000 | 1.000 | 1.000 | | -0.00 |

Marked slower: none. X1 (exceptional) has a checksum and no time in the players: its cost is the exception's (B-1).

