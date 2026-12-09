## Benchmark regression, Unity 6000.0.85f2 Mono player (mono)

`Unity 6000.0.85f2 Mono player (Mono), stripping Disabled, incremental GC; Linux 7.0 Ubuntu 26.04 64bit X64; AMD EPYC 9V45 96-Core Processor (4 cores), GitHub-hosted ubuntu26 20261129.15.1; candidate working tree, 1904d1e412b5; baseline v1.6.0 (55ad50b07d69); 3 passes; checksums against CoreCLR .NET 9.0.23 (net9.0)`

### Blocking gates: **failed**

- the CoreCLR reference ran 9f1fb05316d8, the players 1904d1e412b5: the checksums must come from one commit

- **warning:** time (advisory on mono: no noise floor is measured for mono (results/players/noise-floor.json)): S1.50: 1.120 in the mono player, above its bound 1.10 (worse scenario order: reversed, +8.34 ns)

### Checksums and allocation

Checksums must equal the CoreCLR run's (blocking). Allocation is advisory (B-6): collections and heap growth over 256,000 operations after a full collection; heap growth comes in blocks, so up to 4096 B counts as 0.

| Scenario | | Checksum | Zero-alloc (CoreCLR) | v1.6.0 | Candidate |
|---|---|---|:---:|---:|---:|
| S1.100 | Result<int, enum>: Map, Bind, Ensure, Tap, Match; 100% success | = CoreCLR 20968250 | yes | 0 B | 0 B |
| S1.90 | Result<int, enum>: Map, Bind, Ensure, Tap, Match; 90% success | = CoreCLR 18589150 | yes | 0 B | 0 B |
| S1.50 | Result<int, enum>: Map, Bind, Ensure, Tap, Match; 50% success | = CoreCLR 8976750 | yes | 0 B | 0 B |
| S2 | Result<class, string>: lookup, Ensure, Map, Bind, Match | = CoreCLR 84810 | yes | 0 B | 0 B |
| S3 | Result<48-byte struct, enum>: Ensure, Map, Bind, Match | = CoreCLR 294213 | yes | 0 B | 0 B |
| S4 | Lambdas that capture per-call state (closures) | = CoreCLR 2565568 |  | 413 collection(s) | 413 collection(s) |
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
| S1.100 | 70.77 | 73.63 | 1.000 | 1.040 | 1.040 | 1.10 | +2.86 |
| S1.90 | 70.95 | 76.30 | 0.980 | 1.075 | 1.075 | 1.10 | +5.34 |
| S1.50 | 69.26 | 77.60 | 0.988 | 1.120 | **1.120** | 1.10 | +8.34 |
| S2 | 164.69 | 164.63 | 0.993 | 1.000 | 1.000 | 1.10 | -0.07 |
| S3 | 93.44 | 93.07 | 0.996 | 0.992 | 0.996 | 1.10 | -0.36 |
| S4 | 402.73 | 406.48 | 1.001 | 1.009 | 1.009 | 1.10 | +3.75 |
| S5 | 190.91 | 192.56 | 1.002 | 1.009 | 1.009 | 1.10 | +1.65 |
| S6.tuple | 69.61 | 71.17 | 1.022 | 0.963 | 1.022 | 1.10 | +1.56 |
| S6.params | 361.48 | 368.06 | 1.018 | 1.008 | 1.018 | 1.10 | +6.58 |
| S7 | 60.04 | 60.16 | 0.998 | 1.002 | 1.002 | 1.10 | +0.11 |
| M1.int | 93.48 | 94.12 | 1.007 | 1.001 | 1.007 | 1.10 | +0.64 |
| M2.class | 284.40 | 287.83 | 1.012 | 0.997 | 1.012 | 1.10 | +3.43 |
| F1 | 134.56 | 137.64 | 1.023 | 0.988 | 1.023 | 1.10 | +3.08 |
| L1 | 205.15 | 214.50 | 1.009 | 1.046 | 1.046 | 1.10 | +9.35 |
| C1 | 147.22 | 145.91 | 0.988 | 0.991 | 0.991 | 1.10 | -1.31 |
| A1 | 273.03 | 279.14 | 1.015 | 1.022 | 1.022 | 1.10 | +6.12 |
| A2 | 844.46 | 849.88 | 1.006 | 0.990 | 1.006 | 1.10 | +5.42 |
| A3 | 675.15 | 688.77 | 0.999 | 1.020 | 1.020 | 1.10 | +13.62 |
| A4 | 366.23 | 373.59 | 1.002 | 1.020 | 1.020 | 1.10 | +7.36 |
| calibration (no library code) | 1.40 | 1.41 | 1.003 | 1.000 | 1.003 | | +0.00 |

Marked slower: S1.50. X1 (exceptional) has a checksum and no time in the players: its cost is the exception's (B-1).

