## Benchmark regression, Unity 6000.0.85f2 IL2CPP player (il2cpp-release) — A/A run

`Unity 6000.0.85f2 IL2CPP player (IL2CPP Faster runtime, Release, IL2CPP compiler configuration Release, code generation OptimizeSpeed), stripping Minimal, incremental GC; Linux 7.0 Ubuntu 26.04 64bit X64; AMD EPYC 9V74 80-Core Processor (4 cores), GitHub-hosted ubuntu26 20261129.15.1; candidate v1.6.0 (55ad50b07d69), 6cd46998fcc7; baseline v1.6.0 (55ad50b07d69); 3 passes; checksums against CoreCLR .NET 9.0.23 (net9.0), A/A (the baseline in both roles)`

### Blocking gates: passed

Both players ran baseline.json's catalogue, built as the il2cpp-release configuration with optimized code; every checksum of every process equals CoreCLR's.

- note: A2: zero-allocation on CoreCLR, but the il2cpp-release player saw 3 collection(s) in the baseline role (B-6, advisory)
- note: A2: zero-allocation on CoreCLR, but the il2cpp-release player saw 3 collection(s) in the candidate role (B-6, advisory)
- note: A3: zero-allocation on CoreCLR, but the il2cpp-release player saw ~1364.32 B/op in the baseline role (B-6, advisory)
- note: A3: zero-allocation on CoreCLR, but the il2cpp-release player saw ~1364.32 B/op in the candidate role (B-6, advisory)

### Checksums and allocation

Checksums must equal the CoreCLR run's (blocking). Allocation is advisory (B-6): collections and heap growth over 256,000 operations after a full collection; heap growth comes in blocks, so up to 8192 B counts as 0.

| Scenario | | Checksum | Zero-alloc (CoreCLR) | v1.6.0 | Candidate |
|---|---|---|:---:|---:|---:|
| S1.100 | Result<int, enum>: Map, Bind, Ensure, Tap, Match; 100% success | = CoreCLR 20968250 | yes | 0 B | 0 B |
| S1.90 | Result<int, enum>: Map, Bind, Ensure, Tap, Match; 90% success | = CoreCLR 18589150 | yes | 0 B | 0 B |
| S1.50 | Result<int, enum>: Map, Bind, Ensure, Tap, Match; 50% success | = CoreCLR 8976750 | yes | 0 B | 0 B |
| S2 | Result<class, string>: lookup, Ensure, Map, Bind, Match | = CoreCLR 84810 | yes | 0 B | 0 B |
| S3 | Result<48-byte struct, enum>: Ensure, Map, Bind, Match | = CoreCLR 294213 | yes | 0 B | 0 B |
| S4 | Lambdas that capture per-call state (closures) | = CoreCLR 2565568 |  | 1 collection(s) | 1 collection(s) |
| S5 | MapSafe, nothing thrown | = CoreCLR 5509 |  | ~179.824 B/op | ~179.824 B/op |
| S6.tuple | CombineValues of 3 results (tuple) | = CoreCLR 1354088 | yes | 0 B | 0 B |
| S6.params | CombineValues of 6 results (params array) | = CoreCLR 904346 |  | 1 collection(s) | 1 collection(s) |
| S7 | Maybe: TryFind, Where, Map, GetValueOrDefault; 5% misses | = CoreCLR 89800 | yes | 0 B | 0 B |
| M1.int | Many call sites: 16 Result<int, enum> pipelines, distinct lambdas | = CoreCLR 17386062 | yes | 0 B | 0 B |
| M2.class | Many call sites: 16 Result<class, string> pipelines, distinct lambdas | = CoreCLR 2635508 | yes | 0 B | 0 B |
| F1 | Failure-heavy: 75% fail; MapError, OrElse, Ensure, MapError, OrElse | = CoreCLR 60895 | yes | 0 B | 0 B |
| L1 | Long chain: 13 steps on Result<int, enum> | = CoreCLR 10662627 | yes | 0 B | 0 B |
| C1 | Conversions: Maybe to Result to Maybe to Result | = CoreCLR 83960 | yes | 0 B | 0 B |
| A1 | Async pipeline, source already completed | = CoreCLR 43254500 | yes | 0 B | 0 B |
| A2 | Async pipeline, source pending | = CoreCLR 43254500 | yes | 3 collection(s) | 3 collection(s) |
| A3 | Async pipeline, one real await mid-chain | = CoreCLR 14396900 | yes | ~1364.32 B/op | ~1364.32 B/op |
| A4 | Async MapSafe, source completed | = CoreCLR 5509 |  | ~179.792 B/op | ~179.792 B/op |
| X1 | MapSafe, every call throws (reported separately) | = CoreCLR -400 |  | ~647.68 B/op | ~647.04 B/op |

### Time (advisory)

Candidate/baseline time per pipeline, B-4's statistic: each ratio is the geometric mean over the two variant orders; the statistic is the worse of the two scenario orders. A row is marked when it is slower than its bound (10%, or a declared worst case's player_bound). The gate is advisory: no noise floor is measured for il2cpp-release (results/players/noise-floor.json).

| Scenario | Baseline ns | Candidate ns | Catalogue order | Reversed order | Statistic | Bound | Δ ns |
|---|---:|---:|---:|---:|---:|---:|---:|
| S1.100 | 29.26 | 29.43 | 1.006 | 0.985 | 1.006 | 1.10 | +0.17 |
| S1.90 | 28.96 | 29.21 | 1.009 | 0.992 | 1.009 | 1.10 | +0.26 |
| S1.50 | 25.32 | 25.47 | 1.006 | 1.001 | 1.006 | 1.10 | +0.15 |
| S2 | 101.43 | 101.95 | 1.005 | 0.996 | 1.005 | 1.10 | +0.51 |
| S3 | 97.06 | 96.98 | 0.999 | 0.996 | 0.999 | 1.10 | -0.08 |
| S4 | 170.27 | 170.17 | 0.999 | 0.987 | 0.999 | 1.10 | -0.10 |
| S5 | 52.67 | 52.69 | 0.983 | 1.000 | 1.000 | 1.10 | +0.03 |
| S6.tuple | 39.82 | 39.94 | 1.003 | 1.000 | 1.003 | 1.10 | +0.12 |
| S6.params | 306.92 | 307.40 | 0.995 | 1.002 | 1.002 | 1.10 | +0.48 |
| S7 | 59.02 | 59.07 | 0.990 | 1.001 | 1.001 | 1.10 | +0.05 |
| M1.int | 54.12 | 54.24 | 1.000 | 1.002 | 1.002 | 1.10 | +0.11 |
| M2.class | 190.61 | 191.20 | 0.996 | 1.003 | 1.003 | 1.10 | +0.59 |
| F1 | 36.44 | 36.46 | 0.999 | 1.000 | 1.000 | 1.10 | +0.01 |
| L1 | 77.64 | 77.68 | 0.999 | 1.001 | 1.001 | 1.10 | +0.04 |
| C1 | 81.80 | 81.94 | 1.002 | 0.998 | 1.002 | 1.10 | +0.14 |
| A1 | 184.29 | 184.46 | 1.001 | 0.989 | 1.001 | 1.10 | +0.17 |
| A2 | 2007.75 | 2019.02 | 1.001 | 1.006 | 1.006 | 1.10 | +11.27 |
| A3 | 1444.31 | 1450.16 | 1.002 | 1.004 | 1.004 | 1.10 | +5.85 |
| A4 | 177.08 | 177.75 | 1.004 | 0.988 | 1.004 | 1.10 | +0.67 |
| calibration (no library code) | 1.63 | 1.63 | 1.001 | 1.000 | 1.001 | | +0.00 |

Marked slower: none. X1 (exceptional) has a checksum and no time in the players: its cost is the exception's (B-1).

