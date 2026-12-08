## `Ensure` with an error factory: what happens to existing calls (issue #91)

Round 2 (NOPE 1.4.1, `develop` at `022f845`, harness at `fe9ee42`), C# 9, .NET 9. The value is -1 in every call, so the predicate fails. Built and run by
`OverloadProbe/run.sh`. "Overload" is `Ensure(Func<T, bool> predicate, Func<T, E> errorFactory)`.

| Call | NOPE 1.4.1 | Plus the overload in NOPE's namespace | Plus the overload in the caller's namespace |
|---|---|---|---|
| `Result<int, string>`: `.Ensure(x => x > 0, null)` | failure, error `null` | **does not compile (`CS0121`, ambiguous call)** | **throws `NullReferenceException`** |
| `Result<int, string>`: `.Ensure(x => x > 0, default)` | failure, error `null` | **does not compile (`CS0121`, ambiguous call)** | **throws `NullReferenceException`** |
| `Result<int, Code>` (enum): `.Ensure(x => x > 0, default)` | failure, error `None` | **does not compile (`CS0121`, ambiguous call)** | **throws `NullReferenceException`** |
| `Result<int, Problem>` (struct): `.Ensure(x => x > 0, default)` | failure, error `Problem { Id = 0 }` | **does not compile (`CS0121`, ambiguous call)** | **throws `NullReferenceException`** |
| `Result<int, string>`: `.Ensure(x => x > 0, "negative")` | failure, error `negative` | compiles (not run: the project has errors) | failure, error `negative` |
| `Result<int, string>`: `.EnsureWith(x => x > 0, x => x + " is negative")` | failure, error `-1 is negative` | compiles (not run: the project has errors) | failure, error `-1 is negative` |
