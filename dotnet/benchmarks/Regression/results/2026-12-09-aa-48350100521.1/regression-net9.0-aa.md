## Benchmark regression, CoreCLR net9.0 — A/A run

`.NET 9.0.23 (net9.0), Ubuntu 26.04.1 LTS X64, AMD EPYC 9V74 80-Core Processor (4 cores), GitHub-hosted ubuntu26 20261129.15.1; candidate v1.6.0 (55ad50b07d69), 1cfba604eb5a (merge of head e764337e07f9); baseline v1.6.0 (55ad50b07d69); 3 passes, A/A (the baseline in both roles)`

### Blocking gates: passed

Checksums agree in every scenario and every process; no zero-allocation scenario allocates; no other scenario allocates more than v1.6.0 without a recorded reason.

### Checksums and allocation (exact, B/op)

| Scenario | | Checksum | Zero-alloc | v1.6.0 B/op | Candidate B/op | Verdict |
|---|---|---|:---:|---:|---:|---|
| S1.100 | Result<int, enum>: Map, Bind, Ensure, Tap, Match; 100% success | ok 655250 | yes | 0 | 0 | ok |
| S1.90 | Result<int, enum>: Map, Bind, Ensure, Tap, Match; 90% success | ok 580900 | yes | 0 | 0 | ok |
| S1.50 | Result<int, enum>: Map, Bind, Ensure, Tap, Match; 50% success | ok 280500 | yes | 0 | 0 | ok |
| S2 | Result<class, string>: lookup, Ensure, Map, Bind, Match | ok 84810 | yes | 0 | 0 | ok |
| S3 | Result<48-byte struct, enum>: Ensure, Map, Bind, Match | ok 294213 | yes | 0 | 0 | ok |
| S4 | Lambdas that capture per-call state (closures) | ok 80174 |  | 160.096 | 160.096 | ok |
| S5 | MapSafe, nothing thrown | ok 5509 |  | 97.6 | 97.6 | ok |
| S6.tuple | CombineValues of 3 results (tuple) | ok 1354088 | yes | 0 | 0 | ok |
| S6.params | CombineValues of 6 results (params array) | ok 904346 |  | 182.688 | 182.688 | ok |
| S7 | Maybe: TryFind, Where, Map, GetValueOrDefault; 5% misses | ok 89800 | yes | 0 | 0 | ok |
| M1.int | Many call sites: 16 Result<int, enum> pipelines, distinct lambdas | ok 655025 | yes | 0 | 0 | ok |
| M2.class | Many call sites: 16 Result<class, string> pipelines, distinct lambdas | ok 81770 | yes | 0 | 0 | ok |
| F1 | Failure-heavy: 75% fail; MapError, OrElse, Ensure, MapError, OrElse | ok 60895 | yes | 0 | 0 | ok |
| L1 | Long chain: 13 steps on Result<int, enum> | ok 315979 | yes | 0 | 0 | ok |
| C1 | Conversions: Maybe to Result to Maybe to Result | ok 83960 | yes | 0 | 0 | ok |
| A1 | Async pipeline, source already completed | ok 1351700 | yes | 0 | 0 | ok |
| A2 | Async pipeline, source pending | ok 1351700 | yes | 0 | 0 | ok |
| A3 | Async pipeline, one real await mid-chain | ok 449900 | yes | 0 | 0 | ok |
| A4 | Async MapSafe, source completed | ok 5509 |  | 97.6 | 97.6 | ok |
| X1 | MapSafe, every call throws (reported separately) | ok -400 |  | 568 | 568 | ok |

### Time (advisory)

Candidate/baseline time per pipeline; above 1.00 the candidate is slower. A row is marked when it is slower by more than 5% and more than 0.5 ns (isolated: also outside both 99.9% confidence intervals). Timing does not block: shared runners are noisier than the threshold. The noise floor (results/noise-floor.json, 3 run(s) of the same code in both roles on GitHub-hosted ubuntu26 20261129.15.1, GitHub-hosted ubuntu26 20261207.23.1 (AMD EPYC 7763 64-Core Processor, AMD EPYC 9V74 80-Core Processor)): mixed statistic 0.979 to 1.084 (largest L1), 90% of rows within ±3.5%; isolated ratio 0.887 to 1.132 (largest A1), 90% of rows within ±5.3%.

Mixed call sites (B-4): each ratio is the geometric mean over the two variant orders; the statistic is the worse of the two scenario orders.

| Scenario | Baseline ns | Candidate ns | Catalogue order | Reversed order | Statistic | Δ ns | Isolated: baseline ns | candidate ns | ratio | Δ ns |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| S1.100 | 17.03 | 17.03 | 0.999 | 1.000 | 1.000 | +0.00 | 4.87 | 4.86 | 0.999 | -0.00 |
| S1.90 | 15.88 | 15.89 | 1.000 | 1.000 | 1.000 | +0.01 | 4.17 | 4.17 | 1.000 | -0.00 |
| S1.50 | 15.60 | 15.59 | 1.000 | 0.999 | 1.000 | -0.01 | 4.43 | 4.45 | 1.003 | +0.01 |
| S2 | 11.09 | 11.09 | 1.000 | 0.999 | 1.000 | +0.00 | 7.46 | 7.45 | 0.999 | -0.01 |
| S3 | 76.57 | 78.70 | 1.010 | 1.028 | 1.028 | +2.14 | 84.90 | 75.32 | 0.887 | -9.58 |
| S4 | 37.68 | 37.89 | 1.005 | 0.987 | 1.005 | +0.21 | 37.80 | 38.21 | 1.011 | +0.41 |
| S5 | 30.53 | 30.76 | 1.008 | 0.999 | 1.008 | +0.23 | 22.17 | 22.02 | 0.993 | -0.15 |
| S6.tuple | 31.46 | 31.45 | 1.000 | 0.999 | 1.000 | -0.00 | 4.63 | 4.65 | 1.004 | +0.02 |
| S6.params | 44.15 | 44.21 | 0.983 | 1.001 | 1.001 | +0.06 | 43.46 | 44.56 | 1.025 | +1.10 |
| S7 | 8.11 | 8.11 | 1.000 | 0.996 | 1.000 | +0.00 | 8.17 | 8.20 | 1.004 | +0.03 |
| M1.int | 29.55 | 29.54 | 1.000 | 0.963 | 1.000 | -0.01 | 16.99 | 17.18 | 1.011 | +0.19 |
| M2.class | 30.48 | 30.56 | 1.003 | 0.997 | 1.003 | +0.08 | 33.19 | 31.28 | 0.943 | -1.90 |
| F1 | 8.26 | 8.31 | 0.999 | 1.006 | 1.006 | +0.05 | 6.15 | 6.15 | 0.999 | -0.00 |
| L1 | 20.16 | 21.84 | 1.002 | 1.084 | **1.084** | +1.68 | 18.39 | 18.75 | 1.020 | +0.37 |
| C1 | 11.86 | 11.86 | 1.000 | 0.992 | 1.000 | +0.01 | 10.67 | 10.66 | 0.999 | -0.01 |
| A1 | 85.71 | 90.03 | 0.995 | 1.050 | **1.050** | +4.32 | 77.66 | 77.36 | 0.996 | -0.31 |
| A2 | 306.17 | 309.18 | 0.999 | 1.010 | 1.010 | +3.00 | 311.67 | 307.96 | 0.988 | -3.70 |
| A3 | 237.90 | 245.34 | 0.970 | 1.031 | 1.031 | +7.45 | 242.48 | 240.26 | 0.991 | -2.21 |
| A4 | 51.85 | 53.13 | 0.997 | 1.025 | 1.025 | +1.28 | 51.00 | 51.61 | 1.012 | +0.61 |
| calibration (no library code) | 2.10 | 2.10 | 1.000 | 1.000 | 1.000 | -0.00 | | | | |

Reported separately (the exception's cost swamps the library's; isolated mode only, not in the mixed runs):

| Scenario | | Baseline ns | Candidate ns | Ratio |
|---|---|---:|---:|---:|
| X1 | MapSafe, every call throws (reported separately) | 3578 | 3631 | 1.015 |

Marked slower: L1, A1. The many-call-site scenarios (M1.int, M2.class) are judged by the mixed statistic only (B-4 rule 2); their isolated ratio is shown, never marked.

