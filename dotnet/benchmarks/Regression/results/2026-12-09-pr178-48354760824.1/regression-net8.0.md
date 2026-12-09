## Benchmark regression, CoreCLR net8.0

`.NET 8.0.34 (net8.0), Ubuntu 26.04.1 LTS X64, AMD EPYC 9V74 80-Core Processor (4 cores), GitHub-hosted ubuntu26 20261129.15.1; candidate working tree, aa0d8d62ee48 (merge of head 2826ab868fc7); baseline v1.6.0 (55ad50b07d69); 3 passes`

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
| X1 | MapSafe, every call throws (reported separately) | ok -400 |  | 640 | 640 | ok |

### Time (advisory)

Candidate/baseline time per pipeline; above 1.00 the candidate is slower. A row is marked when it is slower by more than 5% and more than 0.5 ns (isolated: also outside both 99.9% confidence intervals). Timing does not block: shared runners are noisier than the threshold. The noise floor (results/noise-floor.json, 3 run(s) of the same code in both roles on GitHub-hosted ubuntu26 20261129.15.1 (AMD EPYC 7763 64-Core Processor, AMD EPYC 9V45 96-Core Processor, AMD EPYC 9V74 80-Core Processor)): mixed statistic 0.974 to 1.109 (largest A4), 90% of rows within ±3.4%; isolated ratio 0.899 to 1.103 (largest A1), 90% of rows within ±6.1%.

Mixed call sites (B-4): each ratio is the geometric mean over the two variant orders; the statistic is the worse of the two scenario orders.

| Scenario | Baseline ns | Candidate ns | Catalogue order | Reversed order | Statistic | Δ ns | Isolated: baseline ns | candidate ns | ratio | Δ ns |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| S1.100 | 16.18 | 16.21 | 1.000 | 1.002 | 1.002 | +0.03 | 4.54 | 4.52 | 0.996 | -0.02 |
| S1.90 | 6.62 | 6.63 | 1.002 | 1.001 | 1.002 | +0.01 | 4.55 | 4.73 | 1.038 | +0.17 |
| S1.50 | 9.55 | 9.55 | 1.000 | 1.000 | 1.000 | +0.00 | 5.67 | 5.66 | 0.998 | -0.01 |
| S2 | 9.48 | 9.23 | 0.934 | 0.974 | 0.974 | -0.25 | 6.35 | 6.71 | 1.057 | +0.36 |
| S3 | 107.29 | 108.07 | 0.993 | 1.007 | 1.007 | +0.79 | 108.39 | 108.35 | 1.000 | -0.04 |
| S4 | 28.64 | 29.25 | 1.021 | 1.013 | 1.021 | +0.61 | 26.62 | 27.45 | 1.031 | +0.83 |
| S5 | 18.13 | 18.26 | 1.008 | 0.995 | 1.008 | +0.14 | 17.16 | 17.12 | 0.998 | -0.04 |
| S6.tuple | 4.37 | 4.37 | 1.001 | 1.000 | 1.001 | +0.00 | 4.36 | 4.36 | 1.001 | +0.00 |
| S6.params | 41.36 | 41.35 | 0.996 | 1.000 | 1.000 | -0.00 | 39.31 | 41.70 | 1.061 | +2.39 |
| S7 | 6.53 | 6.53 | 1.000 | 0.999 | 1.000 | +0.00 | 6.93 | 6.92 | 0.999 | -0.01 |
| M1.int | 14.93 | 15.44 | 1.001 | 1.034 | 1.034 | +0.51 | 14.01 | 13.72 | 0.979 | -0.29 |
| M2.class | 29.17 | 29.11 | 0.998 | 0.992 | 0.998 | -0.06 | 23.25 | 54.69 | 2.352 | +31.44 |
| F1 | 7.72 | 7.61 | 0.986 | 0.962 | 0.986 | -0.11 | 6.21 | 6.23 | 1.003 | +0.02 |
| L1 | 18.30 | 18.46 | 1.000 | 1.008 | 1.008 | +0.15 | 17.47 | 17.32 | 0.992 | -0.14 |
| C1 | 10.66 | 11.31 | 1.001 | 1.061 | **1.061** | +0.65 | 9.85 | 9.85 | 1.000 | +0.00 |
| A1 | 94.44 | 96.16 | 1.018 | 1.000 | 1.018 | +1.72 | 93.36 | 102.99 | 1.103 | +9.63 |
| A2 | 342.87 | 345.51 | 1.008 | 0.997 | 1.008 | +2.64 | 321.75 | 320.74 | 0.997 | -1.01 |
| A3 | 267.64 | 268.29 | 0.996 | 1.002 | 1.002 | +0.65 | 255.26 | 253.91 | 0.995 | -1.35 |
| A4 | 60.57 | 61.53 | 0.993 | 1.016 | 1.016 | +0.96 | 58.98 | 58.53 | 0.992 | -0.45 |
| calibration (no library code) | 1.63 | 1.63 | 1.000 | 0.999 | 1.000 | -0.00 | | | | |

Reported separately (the exception's cost swamps the library's; isolated mode only, not in the mixed runs):

| Scenario | | Baseline ns | Candidate ns | Ratio |
|---|---|---:|---:|---:|
| X1 | MapSafe, every call throws (reported separately) | 6904 | 6900 | 0.999 |

Marked slower: C1. The many-call-site scenarios (M1.int, M2.class) are judged by the mixed statistic only (B-4 rule 2); their isolated ratio is shown, never marked.

