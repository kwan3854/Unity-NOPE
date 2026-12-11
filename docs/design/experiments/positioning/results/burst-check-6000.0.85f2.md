## Burst check, Unity 6000.0.85f2

- Round: 3 (the runtime of #91 merged with develop `6faa042`, at `69959d0` on `kwan3854/nope-api-91`, 2026-12-11, candidate 7 added; round 2 was the runtime of #90, candidates 5 and 6; round 1 was NOPE 1.4.1 at `04779a1`, candidates 1 to 4)
- Burst enabled: True; synchronous compilation of function pointers in the Editor

| Candidate | Burst | Detail |
|---|---|---|
| 1. `Result<int, GameError>` constructed, branched on and read (`Value`, `Error`) | compiled | Burst code returned 41 for 41 |
| 2. `TryGetValue(out value)` | compiled | Burst code returned 41 for 41 |
| 3. Prototype `MapF<..., TFunc>(TFunc)` with a struct functor | compiled | Burst code returned 42 for 41 |
| 4. NOPE's `Map(Func<T, TNew>)` with a non-capturing lambda | not compiled | ran as managed code (returned 42 for 41) |
| 5. `Deconstruct` of `Result` (#90): `var (isSuccess, value, error) = r` and `r is (true, var v, _)` | compiled | Burst code returned 41 for 41 |
| 6. `Deconstruct` of `Maybe` (#90): `m is (true, var v)` on `Maybe<int>.From(x)` | compiled | Burst code returned 41 for 41 |
| 7. `GetValueOrDefault(defaultValue)` and `GetValueOrDefault()` (#91), on a success and on a failure | compiled | Burst code returned 41 for 41 |

Burst diagnostics in the Editor log:

```
Burst error BC1016: The managed function `PositioningBench.DelegateCandidate.<>c.<DelegateMap>b__0_0(PositioningBench.DelegateCandidate.<>c* this, int v) -> int_6bc614bc3bf0693b9e2559d8ae83d0b3 from PositioningBurstDelegate, Version=0.0.0.0, Culture=neutral, PublicKeyToken=null` is not supported
```
