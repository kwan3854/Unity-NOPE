# Probe: what UniTask detection changes for a project that did not enable it

Evidence for [K-1](../../../../03-packaging-and-assemblies.md#k-1-detect-unitask-automatically) (#104).

**Question.** A project has UniTask installed as a package and defines neither `NOPE_UNITASK` nor
`NOPE_AWAITABLE`. If NOPE detected UniTask and switched its UniTask overloads on, what would change in the user
code of that project?

**Method.** The same user code is compiled against the package sources (`Packages/Unity-NOPE/Runtime`, 1.4.1) twice:
without `NOPE_UNITASK` (what the project gets today) and with it (what detection would give it). UniTask 2.5.10
is referenced in both builds.

| File | What it holds |
|---|---|
| `Compile.cs` | Patterns that compile today. The comment on each says what the compiler reports with the overloads. |
| `Run.cs` | The pattern that keeps compiling and behaves differently; prints what happens. |
| `Probe.csproj` | `-p:Overloads=on\|off`, `-p:Mode=compile\|run` |
| `run.sh` | Runs all four builds and prints the compiler errors and the program output. |

```sh
docs/design/experiments/NopeAudit/probes/unitask-autodetect/run.sh
```

**Result** (.NET SDK 9.0.202, macOS arm64):

```
== UniTask overloads off: compile
== UniTask overloads off: run
result.Tap(x => Save(x)) returns Result<Int32, String>
result.Tap(x => SaveThatThrows(x)); as a statement: the exception reaches the caller
result.Tap(x => throw ...); as a statement: the exception reaches the caller
== UniTask overloads on: compile
Compile.cs(15,42): error CS0029: Cannot implicitly convert type 'UniTask<Result<int, string>>' to 'Result<UniTask<int>, string>'
Compile.cs(21,33): error CS0029: Cannot implicitly convert type 'UniTask<Maybe<int>>' to 'Maybe<UniTask<int>>'
Compile.cs(27,16): error CS0121: The call is ambiguous between ... Map<...>(..., Func<TOriginal, TNew>) and ... Map<...>(..., Func<TOriginal, UniTask<TNew>>)
Compile.cs(32,16): error CS0121: The call is ambiguous between ... Bind<...>(...) and ... Bind<...>(..., Func<TOriginal, UniTask<Result<TNew, E>>>)
Compile.cs(37,16): error CS0121: The call is ambiguous between ... Ensure<T, E>(..., Func<T, bool>, E) and ... Ensure<T, E>(..., Func<T, UniTask<bool>>, E)
Compile.cs(44,33): error CS0029: Cannot implicitly convert type 'UniTask<Result<int, string>>' to 'Result<int, string>'
== UniTask overloads on: run
result.Tap(x => Save(x)) returns UniTask<Result<Int32, String>>
result.Tap(x => SaveThatThrows(x)); as a statement: no exception reaches the caller
result.Tap(x => throw ...); as a statement: no exception reaches the caller
```

(Namespaces shortened.) Without the overloads every method compiles and every exception reaches the caller.
With them, six of the seven methods in `Compile.cs` fail to compile (C7 is unaffected), and the `Tap` statement in
`Run.cs` compiles as before but returns a `UniTask` that nobody awaits, so the exception thrown by the lambda
stays inside that task.

**Not covered.** The case where the project defines `NOPE_AWAITABLE` is not probed here: K-1 never enables
detection there, and what both backends do to `async` lambdas is recorded in sections 9 and 10 of the behavior
contract (`docs/testing/behavior-contract.md` on `develop`, after #116).
