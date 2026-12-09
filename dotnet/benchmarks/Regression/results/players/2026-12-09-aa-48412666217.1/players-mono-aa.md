## Benchmark regression, Unity 6000.0.85f2 Mono player (mono) — A/A run

`Unity 6000.0.85f2 Mono player (Mono), stripping Disabled, incremental GC; Linux 7.0 Ubuntu 26.04 64bit X64; AMD EPYC 7763 64-Core Processor (4 cores), GitHub-hosted ubuntu26 20261129.15.1; candidate v1.6.0 (55ad50b07d69), 6cd46998fcc7; baseline v1.6.0 (55ad50b07d69); 3 passes; checksums against CoreCLR .NET 9.0.23 (net9.0), A/A (the baseline in both roles)`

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
| S4 | Lambdas that capture per-call state (closures) | = CoreCLR 2565568 |  | 416 collection(s) | 419 collection(s) |
| S5 | MapSafe, nothing thrown | = CoreCLR 5509 |  | 219 collection(s) | 224 collection(s) |
| S6.tuple | CombineValues of 3 results (tuple) | = CoreCLR 1354088 | yes | 0 B | 0 B |
| S6.params | CombineValues of 6 results (params array) | = CoreCLR 904346 |  | 282 collection(s) | 283 collection(s) |
| S7 | Maybe: TryFind, Where, Map, GetValueOrDefault; 5% misses | = CoreCLR 89800 | yes | 0 B | 0 B |
| M1.int | Many call sites: 16 Result<int, enum> pipelines, distinct lambdas | = CoreCLR 17386062 | yes | 0 B | 0 B |
| M2.class | Many call sites: 16 Result<class, string> pipelines, distinct lambdas | = CoreCLR 2635508 | yes | 0 B | 0 B |
| F1 | Failure-heavy: 75% fail; MapError, OrElse, Ensure, MapError, OrElse | = CoreCLR 60895 | yes | 0 B | 0 B |
| L1 | Long chain: 13 steps on Result<int, enum> | = CoreCLR 10662627 | yes | 0 B | 0 B |
| C1 | Conversions: Maybe to Result to Maybe to Result | = CoreCLR 83960 | yes | 0 B | 0 B |
| A1 | Async pipeline, source already completed | = CoreCLR 43254500 | yes | 0 B | 0 B |
| A2 | Async pipeline, source pending | = CoreCLR 43254500 | yes | 0 B | 0 B |
| A3 | Async pipeline, one real await mid-chain | = CoreCLR 14396900 | yes | 0 B | 0 B |
| A4 | Async MapSafe, source completed | = CoreCLR 5509 |  | 220 collection(s) | 221 collection(s) |
| X1 | MapSafe, every call throws (reported separately) | = CoreCLR -400 |  | 18 collection(s) | 18 collection(s) |

### Time (advisory)

Candidate/baseline time per pipeline, B-4's statistic: each ratio is the geometric mean over the two variant orders; the statistic is the worse of the two scenario orders. A row is marked when it is slower than its bound (10%, or a declared worst case's player_bound). The gate is advisory: no noise floor is measured for mono (results/players/noise-floor.json).

| Scenario | Baseline ns | Candidate ns | Catalogue order | Reversed order | Statistic | Bound | Δ ns |
|---|---:|---:|---:|---:|---:|---:|---:|
| S1.100 | 134.96 | 138.42 | 1.026 | 0.878 | 1.026 | 1.10 | +3.46 |
| S1.90 | 140.92 | 141.35 | 1.003 | 0.942 | 1.003 | 1.10 | +0.43 |
| S1.50 | 134.75 | 132.85 | 0.986 | 0.981 | 0.986 | 1.10 | -1.90 |
| S2 | 179.57 | 181.13 | 1.009 | 1.004 | 1.009 | 1.10 | +1.56 |
| S3 | 160.15 | 164.65 | 1.028 | 1.000 | 1.028 | 1.10 | +4.49 |
| S4 | 570.86 | 576.66 | 1.010 | 0.986 | 1.010 | 1.10 | +5.80 |
| S5 | 314.84 | 312.86 | 0.977 | 0.994 | 0.994 | 1.10 | -1.98 |
| S6.tuple | 123.67 | 120.46 | 0.957 | 0.974 | 0.974 | 1.10 | -3.21 |
| S6.params | 559.20 | 570.63 | 0.984 | 1.020 | 1.020 | 1.10 | +11.43 |
| S7 | 71.14 | 71.23 | 1.001 | 0.998 | 1.001 | 1.10 | +0.08 |
| M1.int | 203.90 | 205.22 | 0.974 | 1.006 | 1.006 | 1.10 | +1.31 |
| M2.class | 370.93 | 372.13 | 1.003 | 1.000 | 1.003 | 1.10 | +1.20 |
| F1 | 216.74 | 217.83 | 1.005 | 0.988 | 1.005 | 1.10 | +1.09 |
| L1 | 478.92 | 483.56 | 0.984 | 1.010 | 1.010 | 1.10 | +4.63 |
| C1 | 195.42 | 194.22 | 0.981 | 0.994 | 0.994 | 1.10 | -1.20 |
| A1 | 440.05 | 449.33 | 0.981 | 1.021 | 1.021 | 1.10 | +9.28 |
| A2 | 1015.51 | 1016.89 | 0.977 | 1.001 | 1.001 | 1.10 | +1.37 |
| A3 | 881.24 | 867.41 | 0.984 | 0.981 | 0.984 | 1.10 | -13.82 |
| A4 | 577.16 | 575.22 | 0.997 | 0.971 | 0.997 | 1.10 | -1.93 |
| calibration (no library code) | 1.86 | 1.86 | 1.000 | 1.000 | 1.000 | | +0.00 |

Marked slower: none. X1 (exceptional) has a checksum and no time in the players: its cost is the exception's (B-1).

