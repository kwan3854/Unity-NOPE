# #203: one form for each drift section

#101 generates the UniTask and `Awaitable` overloads from one template per file. Its first output had to be the
hand-written code byte for byte ([`issue101`](../issue101/README.md)), so 16 places where the two hand-written copies
had drifted apart stayed as `@uniTask` / `@awaitable` sections, each under the template comment "Drift between the
hand-written backends, kept byte for byte until #203". #203 writes each of them once for both backends.

The rules of the issue:
- the form that compiles to fewer IL bytes wins;
- with equal IL, the clearer form wins;
- for a doc comment, the more precise wording wins.

## The 16 sections

| # | Template | UniTask copy | Awaitable copy | Form now, for both | IL |
|---|---|---|---|---|---|
| 1 | `Maybe/MaybeEnumerableExtensions.TryLast` | a blank line at the top of the second block | none | none | equal |
| 2 | `Maybe/MaybeExtensions.Map` | none | a blank line after the `return default(Maybe<TNew>);` guard | the blank line, as in `Bind` and `SelectMany` | equal |
| 3 | `Maybe/MaybeUtilExtensions.General` | "…returns its value, or throws an exception if it has no value." | "…(Awaitable) and returns its value, or throws if no value." | the UniTask wording | equal |
| 4 | `Maybe/MaybeUtilExtensions.General` | "…returns its value, or a provided default if no value." | "…(Awaitable) and returns its value, or a default if no value." | the UniTask wording | equal |
| 5 | `Maybe/MaybeUtilExtensions.General` | two blank lines after `GetValueOrDefault` | one | one | equal |
| 6 | `Result/Result.Combine.Async`, `CombineValues(params …)` | local `r` | local `rr` | `rr`, as in the file's other loop (`Combine(params …)`) | equal |
| 7 | `Result/ResultExtensions.Finally` | no blank line between the two overloads | a blank line | the blank line | equal |
| 8 | `Result/ResultExtensions.Or` | `// --- UniTask --` | `// --- Awaitable ---` | `// --- $Task ---` | equal |
| 9 | `Result/ResultExtensions.OrElse` | `// --- UniTask-based Async Methods (OrElse) ---` | `// --- Awaitable Async Methods (OrElse) ---` | `// --- $Task-based Async Methods (OrElse) ---` | equal |
| 10 | `Result/ResultExtensions.OrElse`, task receiver and task fallback | `return result.IsSuccess ? result : await asyncFallbackFunc();` | `if (result.IsSuccess) return result;` then `return await asyncFallbackFunc();` | `if` and `return` | UniTask −5 bytes |
| 11 | `Result/ResultExtensions.Match`, sync receiver, sync `onSuccess`, task `onFailure` | `if (…) return …;` on one line | on two lines | two lines, as in every other `Match` | equal |
| 12 | `Result/ResultExtensions.Match`, sync receiver, task `onSuccess`, sync `onFailure` | one line | two lines | two lines | equal |
| 13 | `Result/ResultExtensions.Match`, sync receiver, both task | one line | two lines | two lines | equal |
| 14 | `Result/ResultExtensions.Match`, task receiver, sync `onSuccess`, task `onFailure` | `return result.IsSuccess ? … : await …;` | `if` and `return` | `if` and `return` | UniTask −2 bytes |
| 15 | `Result/ResultExtensions.Match`, task receiver, task `onSuccess`, sync `onFailure` | `return result.IsSuccess ? await … : …;` | `if` and `return` | `if` and `return` | UniTask −5 bytes |
| 16 | `Result/ResultExtensions.Match`, task receiver, both task | `return result.IsSuccess ? await … : await …;` | `if` and `return` | `if` and `return` | UniTask −2 bytes |

The parameter names keep their backend suffix (`onFailureAsync`, `onFailureAwaitable`, written `onFailure$Async`):
they are public API.

The same change removes a hand-written `#if NOPE_AWAITABLE` from `Core/Result/Result.Combine.Sync.cs`. It held one
commented-out `using` directive and nothing that compiles. #101 kept it, and its entry in `HandWritten.cs`, so that
its first output equalled the hand-written text. Without code under it, the DLLs do not change (step 1 below).

## Why `if` and `return` is smaller

A ternary whose arms meet in one `return` makes the C# compiler store the arm's value in a temporary local and return
it from the join point. With `if` and `return`, each branch returns on its own path. In the state machine of
`OrElse`, the success branch then leaves the `try` block at once, and the awaited fallback goes straight to the
result local, which saves a local and its store and load:

```text
 call Result`2::get_IsSuccess()
-brfalse.s 5
+brfalse.s 4
 ldloc.2
-stloc.s 4        // the ternary's temporary
-br.s 99          // to the join point
+stloc.1          // the result
+leave.s 125      // out of the try block
 ...
 call UniTask`1/Awaiter::GetResult()
-stloc.s 4
-ldloc.s 4
 stloc.1
```

The four bodies of the UniTask builds lose 2 to 5 bytes each, 14 in all. In the `Awaitable` builds, the ternary was
never there, and the other choice would add the same 14 bytes to them. Both choices were built and measured: with
the ternary in both backends, the UniTask builds stay equal and the four `Awaitable` bodies grow from 292, 289, 388
and 264 bytes to 294, 294, 390 and 269.

## How it was checked

[`ilcompare.sh`](ilcompare.sh) builds `NOPE.Runtime.dll` from each side's runtime, with head's build files, in the 15
define combinations of [`issue101/prove.sh`](../issue101/prove.sh). It says per combination whether the DLLs are equal
byte for byte. Where they differ, it lists every method body whose IL differs. [`ildump`](ildump/Program.cs) writes
each body with its metadata tokens resolved to names, so a row number that moves elsewhere in the file is not a
change.

1. **Sections 1 to 9 and 11 to 13, and the `Result.Combine.Sync.cs` stub (commit 74e2834; a55267f renamed section
   6's local again):** 15 of 15 DLLs are equal byte for byte. These edits change text only.
2. **Sections 10 and 14 to 16, in the `if` form (commit be36e26), and everything else:** the output below. The seven combinations without
   UniTask are equal byte for byte. Each of the eight with UniTask differs in the same four `MoveNext` bodies and in
   nothing else. The state machines' numbers (`d__53`, `d__66`, …) depend on the define set. Their fields show which
   method each one belongs to:

| State machine | Method | IL bytes |
|---|---|---|
| `<Match>d__66` | `Match(UniTask<Result<T, E>>, Func<T, TResult> onSuccess, Func<E, UniTask<TResult>> onFailureAsync)` | 298 → 296 |
| `<Match>d__67` | `Match(UniTask<Result<T, E>>, Func<T, UniTask<TResult>> onSuccessAsync, Func<E, TResult> onFailure)` | 298 → 293 |
| `<Match>d__68` | `Match(UniTask<Result<T, E>>, Func<T, UniTask<TResult>> onSuccessAsync, Func<E, UniTask<TResult>> onFailureAsync)` | 398 → 396 |
| `<OrElse>d__79` | `OrElse(UniTask<Result<T, E>>, Func<UniTask<Result<T, E>>> asyncFallbackFunc)` | 273 → 268 |

C# gives both forms the same meaning: the receiver is awaited first, then exactly one branch runs, and an exception
or a cancellation reaches the caller the same way. The tests run each of the four overloads in every input state of
`AsyncMode`: a task completed or pending, with a value, a fault or a cancellation, and a callback that throws or cancels
before it returns its task. They compare each overload with the synchronous one:
- `Match_UniTask_SyncEqualsAsync_ForEveryShapeAndInputState` and `OrElse_UniTask_SyncEqualsAsync_ForEveryShapeAndInputState`;
- their `Awaitable` twins;
- the TestKit equivalence drivers.

Mutants D13 and E03 now name the `if` form, and CF05 names `rr`. The suite still kills all three.

## Rerun

From anywhere in the repository (needs git, python3 and a .NET 9 SDK; a few minutes):

```sh
docs/design/experiments/issue203/ilcompare.sh                         # base: merge base of origin/develop and HEAD; head: HEAD
docs/design/experiments/issue203/ilcompare.sh <base> <head> [folder]  # the folder keeps the IL dumps of the sets that differ
```

## Output

macOS 26.4.1 arm64, .NET SDK 9.0.202, 2026-12-13, base `e417698` (develop) and head `a55267f`:

```text
#1 no defines, no modules: equal byte for byte
#2 modules only: equal byte for byte
#3 UNITASK: DLLs differ; 4 method bodies differ; IL bytes in all bodies 52656 -> 52642 (-14)
   NOPE.Runtime.Core.Result.ResultExtensions/<Match>d__53`3::MoveNext():Void  298 -> 296
   NOPE.Runtime.Core.Result.ResultExtensions/<Match>d__54`3::MoveNext():Void  298 -> 293
   NOPE.Runtime.Core.Result.ResultExtensions/<Match>d__55`3::MoveNext():Void  398 -> 396
   NOPE.Runtime.Core.Result.ResultExtensions/<OrElse>d__65`2::MoveNext():Void  273 -> 268
#4 UNITASK + SYNC_FAST_PATH: DLLs differ; 4 method bodies differ; IL bytes in all bodies 55160 -> 55146 (-14)
#5 UNITASK + ENABLE_MONO: DLLs differ; 4 method bodies differ; IL bytes in all bodies 55160 -> 55146 (-14)
#6 UNITASK + ENABLE_IL2CPP: DLLs differ; 4 method bodies differ; IL bytes in all bodies 55160 -> 55146 (-14)
#7 UNITASK + SYNC_FAST_PATH, no modules: DLLs differ; 4 method bodies differ; IL bytes in all bodies 53183 -> 53169 (-14)
#8 AWAITABLE (stub): equal byte for byte
#9 AWAITABLE (stub) + ENABLE_MONO: equal byte for byte
#10 AWAITABLE (stub) + ENABLE_IL2CPP: equal byte for byte
#11 AWAITABLE (double): equal byte for byte
#12 AWAITABLE (double) + SYNC_FAST_PATH: equal byte for byte
#13 UNITASK + AWAITABLE: DLLs differ; 4 method bodies differ; IL bytes in all bodies 98620 -> 98606 (-14)
#14 UNITASK + AWAITABLE + SYNC_FAST_PATH: DLLs differ; 4 method bodies differ; IL bytes in all bodies 101124 -> 101110 (-14)
#15 UNITASK + AWAITABLE + ENABLE_IL2CPP: DLLs differ; 4 method bodies differ; IL bytes in all bodies 101124 -> 101110 (-14)
7 of 15 sets equal byte for byte
```

Sets #4 to #7 and #13 to #15 list the same four bodies as #3, with the sizes of the table; the script prints them,
and this copy leaves them out.
