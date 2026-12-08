Round 1 (NOPE 1.4.1 at `04779a1`, first-round harness; not rerun at `022f845` — its fast-path row is the unguarded prototype).

BenchmarkDotNet cross-check of the console harness on CoreCLR. Every benchmark runs in its own process
(compare `coreclr-net9-isolated-rows.md`). BenchmarkDotNet reports the mean, so a row whose StdDev is more
than a tenth of its mean was disturbed by other jobs on the machine and is not used in `positioning.md`.

```

BenchmarkDotNet v0.14.0, macOS 26.4.1 (25E253) [Darwin 25.4.0]
Apple M4 Max, 1 CPU, 16 logical and 16 physical cores
.NET SDK 9.0.202
  [Host]     : .NET 9.0.3 (9.0.325.11113), Arm64 RyuJIT AdvSIMD
  DefaultJob : .NET 9.0.3 (9.0.325.11113), Arm64 RyuJIT AdvSIMD


```
| Method                           | Categories             | Mean       | Error     | StdDev     | Median     | Ratio | RatioSD | Gen0   | Allocated | Alloc Ratio |
|--------------------------------- |----------------------- |-----------:|----------:|-----------:|-----------:|------:|--------:|-------:|----------:|------------:|
| Sync_Baseline                    | 1 sync enum            |   6.238 ns | 0.3927 ns |  1.0817 ns |   6.215 ns |  1.04 |    0.30 |      - |         - |          NA |
| Sync_Nope_Static                 | 1 sync enum            |  23.280 ns | 2.5362 ns |  7.4782 ns |  21.097 ns |  3.87 |    1.53 |      - |         - |          NA |
| Sync_Cfe_Static                  | 1 sync enum            |  16.151 ns | 2.0886 ns |  6.0926 ns |  14.271 ns |  2.69 |    1.19 |      - |         - |          NA |
| Sync_Nope_Closure                | 1 sync enum            |  64.153 ns | 8.6422 ns | 24.9348 ns |  61.810 ns | 10.67 |    4.85 | 0.0268 |     224 B |          NA |
| Sync_Cfe_Closure                 | 1 sync enum            |  35.257 ns | 2.9015 ns |  8.2781 ns |  32.415 ns |  5.86 |    1.92 | 0.0268 |     224 B |          NA |
| Sync_NopePrototype_State         | 1 sync enum            |   5.813 ns | 0.1046 ns |  0.0873 ns |   5.781 ns |  0.97 |    0.22 |      - |         - |          NA |
| Sync_NopePrototype_StructFunctor | 1 sync enum            |   3.458 ns | 0.0670 ns |  0.0744 ns |   3.424 ns |  0.57 |    0.13 |      - |         - |          NA |
|                                  |                        |            |           |            |            |       |         |        |           |             |
| Struct_Nope                      | 2 sync struct error    |   5.884 ns | 0.0837 ns |  0.0654 ns |   5.869 ns |  1.00 |    0.01 |      - |         - |          NA |
| Struct_Cfe                       | 2 sync struct error    |  32.575 ns | 0.5273 ns |  0.4674 ns |  32.430 ns |  5.54 |    0.10 | 0.0135 |     113 B |          NA |
|                                  |                        |            |           |            |            |       |         |        |           |             |
| AsyncSync_Nope_UniTask           | 4 async sync-completed |  72.618 ns | 0.4665 ns |  0.4136 ns |  72.668 ns |  1.00 |    0.01 |      - |         - |          NA |
| AsyncSync_NopePrototype_FastPath | 4 async sync-completed |  33.406 ns | 0.4488 ns |  1.1093 ns |  33.079 ns |  0.46 |    0.02 |      - |         - |          NA |
| AsyncSync_Cfe_Task               | 4 async sync-completed |  74.336 ns | 4.5560 ns | 12.9984 ns |  67.388 ns |  1.02 |    0.18 | 0.0577 |     484 B |          NA |
| AsyncSync_Cfe_ValueTask          | 4 async sync-completed | 107.988 ns | 5.6945 ns | 15.9680 ns | 103.242 ns |  1.49 |    0.22 |      - |         - |          NA |
|                                  |                        |            |           |            |            |       |         |        |           |             |
| AsyncPending_Nope_UniTask        | 5 async suspended      | 231.463 ns | 4.5322 ns |  7.6959 ns | 228.784 ns |  1.00 |    0.05 |      - |         - |          NA |
| AsyncPending_Cfe_Task            | 5 async suspended      | 283.349 ns | 2.3791 ns |  2.1090 ns | 283.197 ns |  1.23 |    0.04 | 0.1154 |     968 B |          NA |
| AsyncPending_Cfe_ValueTask       | 5 async suspended      | 323.504 ns | 3.9283 ns |  5.2441 ns | 323.082 ns |  1.40 |    0.05 | 0.1259 |    1056 B |          NA |
