# BenchmarkDotNet, CoreCLR (.NET 9.0.3, Arm64 RyuJIT), Apple M4 Max

`NopeAudit.Bdn`, job: 8 warm-up and 15 measured iterations. One invocation runs the pipeline over 1000 entities,
so the table shows ns per pipeline (mean / 1000) and bytes per pipeline (allocated / 1000).

`mixed = yes` means every other case ran for 120 ms in the same process before the measurement.

The run shared the machine with other build jobs. Rows whose error is above 5% of the mean are marked `noisy`
and are not quoted in the design documents. The `B/op` column is exact either way.

| Scenario | Variant | mixed | ns/op | error | B/op | |
|---|---|---|---:|---:|---:|---|
| A1 async pipeline, source already completed | current | no | 55.84 | 6.16 | 0.0 | noisy |
| A1 async pipeline, source already completed | next | no | 20.04 | 0.25 | 0.0 |  |
| A1 async pipeline, source already completed | next+inline | no | 21.79 | 2.54 | 0.0 | noisy |
| A2 async pipeline, source pending | current | no | 125.90 | 1.00 | 0.0 |  |
| A2 async pipeline, source pending | next | no | 135.40 | 1.62 | 0.0 |  |
| A2 async pipeline, source pending | next+inline | no | 139.55 | 2.65 | 0.0 |  |
| A3 async pipeline, one real await mid-chain | current | no | 97.92 | 1.09 | 0.0 |  |
| A3 async pipeline, one real await mid-chain | next | no | 79.29 | 7.90 | 0.0 | noisy |
| A3 async pipeline, one real await mid-chain | next+inline | no | 89.53 | 21.11 | 0.0 | noisy |
| A4 async MapSafe, completed | current | no | 25.40 | 0.66 | 97.6 |  |
| A4 async MapSafe, completed | next | no | 4.86 | 0.06 | 0.0 |  |
| A4 async MapSafe, completed | next+inline | no | 4.91 | 0.08 | 0.0 |  |
| S1 small-struct pipeline, 100% ok | current | no | 5.17 | 1.02 | 0.0 | noisy |
| S1 small-struct pipeline, 100% ok | next | no | 2.18 | 0.07 | 0.0 |  |
| S1 small-struct pipeline, 100% ok | next+inline | no | 2.20 | 0.04 | 0.0 |  |
| S1 small-struct pipeline, 50% ok | current | no | 2.64 | 0.07 | 0.0 |  |
| S1 small-struct pipeline, 50% ok | next | no | 2.47 | 0.05 | 0.0 |  |
| S1 small-struct pipeline, 50% ok | next+inline | no | 2.44 | 0.05 | 0.0 |  |
| S1 small-struct pipeline, 90% ok | current | no | 2.46 | 0.03 | 0.0 |  |
| S1 small-struct pipeline, 90% ok | next | no | 2.39 | 0.03 | 0.0 |  |
| S1 small-struct pipeline, 90% ok | next+inline | no | 2.41 | 0.06 | 0.0 |  |
| S2 reference payload + string error | current | no | 3.49 | 0.01 | 0.0 |  |
| S2 reference payload + string error | next | no | 3.55 | 0.08 | 0.0 |  |
| S2 reference payload + string error | next+inline | no | 3.56 | 0.02 | 0.0 |  |
| S3 48-byte struct payload | current | no | 15.17 | 1.45 | 0.0 | noisy |
| S3 48-byte struct payload | next | no | 15.63 | 0.26 | 0.0 |  |
| S3 48-byte struct payload | next+inline | no | 15.84 | 1.38 | 0.0 | noisy |
| S4 captured state (closures) | current | no | 15.39 | 0.09 | 160.1 |  |
| S4 captured state (closures) | next | no | 15.39 | 0.10 | 160.1 |  |
| S4 captured state (closures) | next+inline | no | 15.47 | 0.13 | 160.1 |  |
| S4 captured state (TState) | next | no | 3.99 | 0.02 | 0.0 |  |
| S4 captured state (TState) | next+inline | no | 3.92 | 0.02 | 0.0 |  |
| S5 MapSafe, no exception thrown | current | no | 10.08 | 0.07 | 97.6 |  |
| S5 MapSafe, no exception thrown | next | no | 2.68 | 0.03 | 0.0 |  |
| S5 MapSafe, no exception thrown | next+inline | no | 2.69 | 0.03 | 0.0 |  |
| S6 CombineValues (3-tuple) | current | no | 2.03 | 0.01 | 0.0 |  |
| S6 CombineValues (3-tuple) | next | no | 1.98 | 0.02 | 0.0 |  |
| S6 CombineValues (3-tuple) | next+inline | no | 2.04 | 0.18 | 0.0 | noisy |
| S6 CombineValues (params) | current | no | 21.89 | 0.72 | 182.7 |  |
| S6 CombineValues (params) | next | no | 14.17 | 2.54 | 139.3 | noisy |
| S6 CombineValues (params) | next+inline | no | 24.32 | 1.65 | 139.3 | noisy |
| S7 Maybe: dictionary lookup pipeline | current | no | 6.53 | 0.45 | 0.0 | noisy |
| S7 Maybe: dictionary lookup pipeline | next | no | 4.92 | 0.36 | 0.0 | noisy |
| S7 Maybe: dictionary lookup pipeline | next+inline | no | 3.10 | 0.16 | 0.0 | noisy |
| A1 async pipeline, source already completed | current | yes | 34.64 | 3.62 | 0.0 | noisy |
| A1 async pipeline, source already completed | next | yes | 29.95 | 4.23 | 0.0 | noisy |
| A1 async pipeline, source already completed | next+inline | yes | 20.28 | 0.26 | 0.0 |  |
| A2 async pipeline, source pending | current | yes | 134.57 | 4.45 | 0.0 |  |
| A2 async pipeline, source pending | next | yes | 145.60 | 9.23 | 0.0 | noisy |
| A2 async pipeline, source pending | next+inline | yes | 175.98 | 48.47 | 0.0 | noisy |
| A3 async pipeline, one real await mid-chain | current | yes | 108.13 | 9.88 | 0.0 | noisy |
| A3 async pipeline, one real await mid-chain | next | yes | 74.97 | 0.67 | 0.0 |  |
| A3 async pipeline, one real await mid-chain | next+inline | yes | 75.60 | 0.99 | 0.0 |  |
| A4 async MapSafe, completed | current | yes | 26.73 | 0.51 | 97.6 |  |
| A4 async MapSafe, completed | next | yes | 6.51 | 0.39 | 0.0 | noisy |
| A4 async MapSafe, completed | next+inline | yes | 5.98 | 0.04 | 0.0 |  |
| S1 small-struct pipeline, 100% ok | current | yes | 3.28 | 0.01 | 0.0 |  |
| S1 small-struct pipeline, 100% ok | next | yes | 4.49 | 1.34 | 0.0 | noisy |
| S1 small-struct pipeline, 100% ok | next+inline | yes | 2.42 | 0.18 | 0.0 | noisy |
| S1 small-struct pipeline, 50% ok | current | yes | 2.57 | 0.06 | 0.0 |  |
| S1 small-struct pipeline, 50% ok | next | yes | 2.72 | 0.07 | 0.0 |  |
| S1 small-struct pipeline, 50% ok | next+inline | yes | 3.95 | 0.16 | 0.0 |  |
| S1 small-struct pipeline, 90% ok | current | yes | 3.86 | 0.14 | 0.0 |  |
| S1 small-struct pipeline, 90% ok | next | yes | 3.78 | 0.09 | 0.0 |  |
| S1 small-struct pipeline, 90% ok | next+inline | yes | 2.62 | 0.14 | 0.0 | noisy |
| S2 reference payload + string error | current | yes | 3.70 | 0.04 | 0.0 |  |
| S2 reference payload + string error | next | yes | 4.01 | 0.41 | 0.0 | noisy |
| S2 reference payload + string error | next+inline | yes | 3.87 | 0.03 | 0.0 |  |
| S3 48-byte struct payload | current | yes | 15.15 | 0.18 | 0.0 |  |
| S3 48-byte struct payload | next | yes | 15.29 | 0.10 | 0.0 |  |
| S3 48-byte struct payload | next+inline | yes | 17.41 | 3.32 | 0.0 | noisy |
| S4 captured state (closures) | current | yes | 17.61 | 5.18 | 160.1 | noisy |
| S4 captured state (closures) | next | yes | 33.23 | 7.71 | 160.1 | noisy |
| S4 captured state (closures) | next+inline | yes | 15.92 | 1.05 | 160.1 | noisy |
| S4 captured state (TState) | next | yes | 4.49 | 0.67 | 0.0 | noisy |
| S4 captured state (TState) | next+inline | yes | 4.42 | 0.40 | 0.0 | noisy |
| S5 MapSafe, no exception thrown | current | yes | 21.92 | 1.54 | 97.6 | noisy |
| S5 MapSafe, no exception thrown | next | yes | 3.49 | 0.04 | 0.0 |  |
| S5 MapSafe, no exception thrown | next+inline | yes | 3.50 | 0.04 | 0.0 |  |
| S6 CombineValues (3-tuple) | current | yes | 2.62 | 0.07 | 0.0 |  |
| S6 CombineValues (3-tuple) | next | yes | 2.03 | 0.05 | 0.0 |  |
| S6 CombineValues (3-tuple) | next+inline | yes | 2.12 | 0.18 | 0.0 | noisy |
| S6 CombineValues (params) | current | yes | 44.13 | 7.08 | 182.7 | noisy |
| S6 CombineValues (params) | next | yes | 38.62 | 14.38 | 139.3 | noisy |
| S6 CombineValues (params) | next+inline | yes | 22.84 | 1.21 | 139.3 | noisy |
| S7 Maybe: dictionary lookup pipeline | current | yes | 8.54 | 0.57 | 0.0 | noisy |
| S7 Maybe: dictionary lookup pipeline | next | yes | 3.12 | 0.02 | 0.0 |  |
| S7 Maybe: dictionary lookup pipeline | next+inline | yes | 5.17 | 1.82 | 0.0 | noisy |
