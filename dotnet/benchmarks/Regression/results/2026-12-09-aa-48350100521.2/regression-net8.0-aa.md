## Benchmark regression, CoreCLR net8.0 — A/A run

`.NET 8.0.34 (net8.0), Ubuntu 26.04.1 LTS X64, AMD EPYC 7763 64-Core Processor (4 cores), GitHub-hosted ubuntu26 20261129.15.1; candidate v1.6.0 (55ad50b07d69), 1cfba604eb5a (merge of head e764337e07f9); baseline v1.6.0 (55ad50b07d69); 3 passes, A/A (the baseline in both roles)`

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
| S1.100 | 19.90 | 20.47 | 0.991 | 1.029 | 1.029 | +0.57 | 5.89 | 5.81 | 0.986 | -0.08 |
| S1.90 | 18.31 | 18.90 | 0.987 | 1.032 | 1.032 | +0.59 | 6.09 | 6.04 | 0.991 | -0.05 |
| S1.50 | 11.97 | 12.14 | 0.999 | 1.015 | 1.015 | +0.18 | 6.47 | 5.88 | 0.909 | -0.59 |
| S2 | 12.93 | 13.30 | 1.029 | 0.984 | 1.029 | +0.37 | 9.18 | 8.26 | 0.899 | -0.92 |
| S3 | 117.12 | 117.86 | 1.006 | 0.987 | 1.006 | +0.73 | 117.30 | 122.03 | 1.040 | +4.73 |
| S4 | 38.64 | 38.81 | 0.997 | 1.004 | 1.004 | +0.17 | 37.22 | 35.07 | 0.942 | -2.15 |
| S5 | 26.62 | 26.83 | 0.974 | 1.008 | 1.008 | +0.21 | 25.28 | 24.90 | 0.985 | -0.38 |
| S6.tuple | 5.47 | 5.46 | 0.976 | 0.998 | 0.998 | -0.01 | 5.58 | 5.58 | 1.000 | +0.00 |
| S6.params | 52.97 | 52.88 | 0.998 | 0.990 | 0.998 | -0.09 | 53.41 | 53.84 | 1.008 | +0.43 |
| S7 | 8.42 | 8.43 | 1.001 | 1.000 | 1.001 | +0.01 | 8.41 | 8.44 | 1.004 | +0.03 |
| M1.int | 22.92 | 23.56 | 1.005 | 1.028 | 1.028 | +0.64 | 22.09 | 22.40 | 1.014 | +0.30 |
| M2.class | 34.95 | 35.66 | 0.999 | 1.020 | 1.020 | +0.71 | 36.73 | 35.43 | 0.965 | -1.30 |
| F1 | 8.92 | 9.18 | 0.990 | 1.029 | 1.029 | +0.26 | 7.13 | 7.13 | 1.000 | -0.00 |
| L1 | 52.43 | 53.21 | 1.015 | 0.986 | 1.015 | +0.78 | 23.20 | 23.94 | 1.032 | +0.75 |
| C1 | 16.19 | 16.00 | 0.984 | 0.988 | 0.988 | -0.19 | 13.40 | 13.87 | 1.035 | +0.47 |
| A1 | 121.96 | 123.34 | 1.011 | 0.997 | 1.011 | +1.39 | 117.76 | 128.42 | 1.090 | +10.66 |
| A2 | 455.64 | 454.97 | 0.999 | 0.988 | 0.999 | -0.67 | 428.10 | 425.66 | 0.994 | -2.44 |
| A3 | 351.85 | 353.68 | 1.005 | 0.986 | 1.005 | +1.83 | 332.71 | 328.78 | 0.988 | -3.93 |
| A4 | 83.23 | 92.28 | 1.109 | 1.030 | **1.109** | +9.06 | 79.98 | 79.99 | 1.000 | +0.02 |
| calibration (no library code) | 1.86 | 1.86 | 0.999 | 1.000 | 1.000 | -0.00 | | | | |

Reported separately (the exception's cost swamps the library's; isolated mode only, not in the mixed runs):

| Scenario | | Baseline ns | Candidate ns | Ratio |
|---|---|---:|---:|---:|
| X1 | MapSafe, every call throws (reported separately) | 9211 | 9269 | 1.006 |

Marked slower: A4. The many-call-site scenarios (M1.int, M2.class) are judged by the mixed statistic only (B-4 rule 2); their isolated ratio is shown, never marked.

