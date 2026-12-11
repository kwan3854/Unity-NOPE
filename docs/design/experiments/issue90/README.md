# #90 in players and in code size

#90 gives `Result<T, E>`, `Maybe<T>` and `Unit` a `ToString()` of their own and `[DebuggerDisplay]`, and gives
`Result<T, E>` and `Maybe<T>` a `Deconstruct` (an extension method in each type's namespace). This folder checks two of the issue's acceptance points that the test
suites cannot reach, and records one change that was tried and dropped (section 3):

1. **Players.** What `Debug.Log` prints in a player built with Managed Stripping Level High, on Unity 6 Mono, on
   Unity 6 and Unity 7 IL2CPP (the issue's list) and on Unity 7 CoreCLR, that `Deconstruct` and positional patterns
   work there, and that the message of `Value` on a failure is still 1.6.0's.
   [`Issue90Probe.cs`](Issue90Probe.cs) and [`run-probe.sh`](run-probe.sh).
2. **Code size.** How many bytes #90 adds to the IL2CPP reference scenario of
   [`../positioning/unity`](../positioning/unity) and where they go. [`symbol-sizes.sh`](symbol-sizes.sh) and
   [`symbol-diff.py`](symbol-diff.py); `../positioning/unity/sizes.sh` is the measure of record.

## 1. Players

`run-probe.sh` copies `Issue90Probe.cs` into the throwaway "nope" project of `../positioning/unity` (the probe compiles
only under that project's `BENCH_NOPE`), builds a macOS arm64 player at Managed Stripping Level High and starts it
with `-issue90Out <file>`. The probe catches each `Debug.Log(object)` through `Application.logMessageReceived`, so it
compares what the player log shows, not a `ToString()` call of its own. It writes one `ok` or `FAIL` line per case and
quits; the script fails if any line is `FAIL`. The probe file is removed from the project when the script ends, so it
is never part of a size build.

```sh
docs/design/experiments/issue90/run-probe.sh <output folder>                          # Unity 6000.0.85f2, Mono and IL2CPP
docs/design/experiments/issue90/run-probe.sh <output folder> 7000.0.0a23 "il2cpp coreclr"   # Unity 7
```

macOS 26.4.1 arm64, runtime of `kwan3854/nope-api-90` at `45bc8dc`, 2026-12-11. The four reports are identical
except for their first line. `Deconstruct` was a member of `Result` and `Maybe` then; it became an extension method
after the maintainer's review (a member would take over a `Deconstruct` that user code declares). The probe was not
run again for that: the method reads the same two or three fields, and the Unity jobs of CI run the same patterns
(`Suite/Result/DisplayTests.cs`) in the editor and in IL2CPP players.

```text
backend Mono, Unity 6000.0.85f2      (backend IL2CPP, Unity 6000.0.85f2 / backend IL2CPP, Unity 7000.0.0a23 / backend CoreCLR, Unity 7000.0.0a23)
ok   Debug.Log(Result<int, string>.Success(42)) => Success(42)
ok   Debug.Log(Result<int, string>.Failure("not enough gold")) => Failure(not enough gold)
ok   Debug.Log(default(Result<int, string>)) => Failure(null)
ok   Debug.Log(default(Result<string, int>)) => Failure(0)
ok   Debug.Log(Result<string, string>.Success(null)) => Success(null)
ok   Debug.Log(Result<int, Code>.Failure(Code.NotFound)) => Failure(NotFound)
ok   Debug.Log(Result<Result<int, string>, string>.Success(Failure("x"))) => Success(Failure(x))
ok   Debug.Log(Result<Unit, string>.Success(Unit.Value)) => Success(())
ok   Debug.Log(Maybe<int>.From(42)) => Some(42)
ok   Debug.Log(Maybe<int>.None) => None
ok   Debug.Log(Maybe<string>.From("x")) => Some(x)
ok   Debug.Log(Maybe<Maybe<int>>.From(Maybe<int>.None)) => Some(None)
ok   Debug.Log(Unit.Value) => ()
ok   Debug.Log(Result<double, string>.Success(1.5), current culture with a comma (1.5 prints as 1,5)) => Success(1.5)
ok   Result<int, Code>.Failure(Code.NotFound).Value throws => Attempted to access Value of a failed Result.
ok   var (isSuccess, value, error) = Failure("x") => False, 0, x
ok   switch (true, var v, _) / (false, _, var e) on Success(3) => value 3
ok   Maybe<int>.From(4) is (true, var v) => value 4
```

## 2. Code size

Unity 6000.0.85f2 IL2CPP, Release, macOS arm64, the UniTask backend only, built by `../positioning/unity/build.sh`
and measured by its `sizes.sh` (byte-exact `size -m` sections; the dylib file moves in 16 kB pages). "base" is the
project without NOPE, so the scenario's NOPE footprint is nope − base. develop is `7c0e3d8`; #90 is the same
project with the runtime of this branch after the reviews (section 3).

| Stripping | NOPE footprint on develop (sections / code) | #90 adds (sections / code) | Share of the footprint | #90's budget (1 %) |
|---|---:|---:|---:|---|
| Minimal | 2,024,525 / 1,428,652 | +10,112 / +8,072 | 0.50 % | met (20,245 B) |
| High | 289,441 / 221,556 | **+4,668** / +3,788 | **1.61 %** | **not met** (2,894 B) |

`global-metadata.dat` grows by 656 B at Minimal and 440 B at High. Builds are reproducible: develop at High,
rebuilt for the symbol listing below, gave the same 10,983,825 / 8,619,812 bytes, and two High builds of the same
runtime give the same bytes.

### Where the High bytes go

`symbol-sizes.sh nope high` lists every code symbol of the last High build with its size, from the player's dSYM;
`symbol-diff.py <develop.tsv> <90.tsv>` groups the difference:

```text
   +2624  Result<T, E>.ToString: bodies and adjustor thunks (26 symbols)
    +668  Maybe<T>.ToString: bodies and adjustor thunks (6 symbols)
    +680  Display (the shared text helpers) (4 symbols)
      +0  Result<T, E>.Value: getter copies (the failing branch boxes the error) (0 symbols)
      +0  ThrowHelper.ValueOfAFailedResult (0 symbols)
    +704  generic method, method spec and adjustor thunk tables (4 symbols)
     -12  exception tables (renumbered; net only) (66 symbols)
    -296  everything else (58 symbols)
   +4368  total
```

(The listing totals 4,368 B against the 4,668 B of `sizes.sh`; the rest is alignment between functions.)

- **`ToString()`: all of it.** The scenario uses 13 closed `Result<T, E>` and 3 closed `Maybe<T>` types. An override
  is virtual and `object.ToString()` is always reachable, so High stripping keeps one body and one adjustor thunk for
  every closed type that a build uses, printed or not, plus their entries in the generic method tables. A body is
  84 to 572 B; its thunk is an 8 B jump to it, because the overrides are `NoInlining` (section 3). That is about
  205 B per closed type on average, plus about 45 B of table entries: about 250 B per closed type, and the
  `Display` helpers once. What is left in a body (read the state, box `T` or `E`, call a helper) needs the closed
  type, so any override that prints both payloads pays about this much.
- **`[DebuggerDisplay]`, 0 B at High.** UnityLinker removes the attribute: neither the generated C++ nor
  `global-metadata.dat` of the High build contains `{ToString(),nq}`. At Minimal the metadata keeps the two strings.
- **`Deconstruct`, 0 B.** It is not virtual, so High stripping removes it unless it is called. That holds for the
  extension method it became after this measurement too (static, generic); its metadata row moves from the struct to
  `ResultExtensions` and `MaybeExtensions`, which was not measured again.
- **`Value`, 0 B.** Its getter and message are 1.6.0's (section 3).

The 1 % budget was set from the first-round positioning build before any implementation, and #90 says it must be
re-measured before a gate enforces it. The cost grows with the number of closed value-type `Result` and `Maybe`
types a build uses, about 250 B each, not with the size of the application.

## 3. Tried and dropped

Measured the same way, at High, as the change of sections against develop:

| Runtime | High sections | Burst (`../positioning/unity/burst-check.sh`) |
|---|---:|---|
| First version (`838b337`): `ToString()` inlined into the thunks, `Value`'s message names the error | +7,520 B | candidates 1–3 fail: `BC1020: Boxing a valuetype` in `get_Value` |
| + `[MethodImpl(NoInlining)]` on both `ToString()` overrides | +6,496 B | as above |
| + the error boxed in a generic `NoInlining` thrower instead of the getter | +8,012 B | the same `BC1020`, in the thrower |
| **Final: `NoInlining` kept, `Value`'s message dropped** | **+4,668 B** | candidates 1–3 compile, as on develop |
| `Deconstruct` an extension method (after the review) | not measured again | candidates 1–3 compile, and 5 and 6 (`Deconstruct` of `Result` and `Maybe`) |

- **`Value`'s message naming the error** (`Attempted to access Value of a failed Result. Error: NotFound`) needs the
  error as an `object`, so the getter boxed it in its failing branch. Burst does not compile a method that boxes,
  so every Burst job that reads `Value` of a `Result` with an unmanaged error would have stopped compiling, and in
  the check the other Burst methods of the same assembly failed with it. `positioning.md` (section 4.7) promises that
  the types compile under Burst, so the message stays 1.6.0's. It also cost about 1.7 kB at High: about 120 B per
  closed `Result` type with a value-type error, more in every caller the getter is inlined into.
- **A generic thrower** (`ValueOfAFailedResult<E>(E error)`, boxing inside) was meant to keep the box out of the
  getter. It is larger: in shared generic code the call needs a method lookup, larger than the box it replaces, and
  every error type gets a thrower of its own. Burst compiles callees too and rejects it the same way.
- **`NoInlining` on `ToString()`** is kept: clang had copied the body into 8 of the 16 adjustor thunks.
