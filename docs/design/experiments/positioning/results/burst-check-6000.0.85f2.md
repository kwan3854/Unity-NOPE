## Burst check, Unity 6000.0.85f2

- Round: 1 (NOPE 1.4.1 at `04779a1`, first-round harness; not rerun at `022f845`)
- Burst enabled: True; synchronous compilation of function pointers in the Editor

| Candidate | Burst | Detail |
|---|---|---|
| 1. `Result<int, GameError>` constructed, branched on and read (`Value`, `Error`) | compiled | Burst code returned 41 for 41 |
| 2. `TryGetValue(out value)` | compiled | Burst code returned 41 for 41 |
| 3. Prototype `MapF<..., TFunc>(TFunc)` with a struct functor | compiled | Burst code returned 42 for 41 |
| 4. NOPE 1.4.1 `Map(Func<T, TNew>)` with a non-capturing lambda | not compiled | ran as managed code (returned 42 for 41) |

Burst diagnostics in the Editor log:

```
Burst error BC1016: The managed function `PositioningBench.DelegateCandidate.<>c.<DelegateMap>b__0_0(PositioningBench.DelegateCandidate.<>c* this, int v) -> int_6bc614bc3bf0693b9e2559d8ae83d0b3 from PositioningBurstDelegate, Version=0.0.0.0, Culture=neutral, PublicKeyToken=null` is not supported
```
