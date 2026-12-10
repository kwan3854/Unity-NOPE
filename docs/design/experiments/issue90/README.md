# #90 in players and in code size

#90 gives `Result<T, E>`, `Maybe<T>` and `Unit` a `ToString()` of their own, `[DebuggerDisplay]`, and
`Deconstruct`, and the message of `Value` on a failure now names the error. This folder checks two of the issue's
acceptance points that the test suites cannot reach:

1. **Players.** What `Debug.Log` prints in a player built with Managed Stripping Level High, on Unity 6 Mono, on
   Unity 6 and Unity 7 IL2CPP (the issue's list) and on Unity 7 CoreCLR, and that `Value`'s message, `Deconstruct` and
   positional patterns work there.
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

macOS 26.4.1 arm64, runtime of `kwan3854/nope-api-90` at `838b337`, 2026-12-11. The four reports are identical
except for their first line:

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
ok   Result<int, Code>.Failure(Code.NotFound).Value throws => Attempted to access Value of a failed Result. Error: NotFound
ok   var (isSuccess, value, error) = Failure("x") => False, 0, x
ok   switch (true, var v, _) / (false, _, var e) on Success(3) => value 3
ok   Maybe<int>.From(4) is (true, var v) => value 4
```

## 2. Code size

Unity 6000.0.85f2 IL2CPP, Release, macOS arm64, the UniTask backend only, built by `../positioning/unity/build.sh`
and measured by its `sizes.sh` (byte-exact `size -m` sections; the dylib file moves in 16 kB pages). "base" is the
project without NOPE, so the scenario's NOPE footprint is nope − base. develop is `7c0e3d8`; #90 is the same
project with the runtime of `838b337`.

| Stripping | NOPE footprint on develop (sections / code) | #90 adds (sections / code) | Share of the footprint | #90's budget (1 %) |
|---|---:|---:|---:|---|
| Minimal | 2,024,525 / 1,428,652 | +12,972 / +10,816 | 0.64 % | met (20,245 B) |
| High | 289,441 / 221,556 | **+7,520** / +6,540 | **2.60 %** | **not met** (2,894 B) |

`global-metadata.dat` grows by 732 B at Minimal and 516 B at High. Builds are reproducible: develop at High,
rebuilt for the symbol listing below, gave the same 10,983,825 / 8,619,812 bytes.

### Where the High bytes go

`symbol-sizes.sh nope high` lists every code symbol of the last High build with its size, from the player's dSYM;
`symbol-diff.py <develop.tsv> <90.tsv>` groups the difference:

```text
   +3384  Result<T, E>.ToString: bodies and adjustor thunks (26 symbols)
    +924  Maybe<T>.ToString: bodies and adjustor thunks (6 symbols)
    +680  Display (the shared text helpers) (4 symbols)
   +1584  Result<T, E>.Value: getter copies (the failing branch boxes the error) (26 symbols)
    +152  ThrowHelper.ValueOfAFailedResult (2 symbols)
    +704  generic method, method spec and adjustor thunk tables (4 symbols)
     +52  exception tables (renumbered; net only) (67 symbols)
    -288  everything else (58 symbols)
   +7192  total
```

(The listing totals 7,192 B against the 7,520 B of `sizes.sh`; the rest is alignment between functions.)

- **`ToString()`, about 5.7 kB.** The scenario uses 13 closed `Result<T, E>` and 3 closed `Maybe<T>` types. An
  override is virtual and `object.ToString()` is always reachable, so High stripping keeps one body and one adjustor
  thunk for every closed type, plus their entries in the generic method tables. A body is 84 to 572 B; its thunk is
  an 8 B jump to it or, for 8 of the 16 types, a second copy with the body inlined (84 to 172 B). That is about
  270 B per closed type on average, plus about 45 B of table entries. The text itself is built once, in the
  non-generic `Display` helpers; what is left in the body (read the state, box `T` or `E`, call a helper) needs the
  closed type, so any override that prints both payloads pays about this much.
- **`Value`'s message, about 1.7 kB.** The getter's failing branch now boxes the error for
  `ThrowHelper.ValueOfAFailedResult(object)`. Each closed type has two getter copies (the getter and its adjustor
  thunk): 18 copies grow by 60 B (a value-type error, which is boxed), 6 by 4 B (a reference-type error: no box),
  and the fully shared copy and its twin by 240 B each. The success path is unchanged. No call site lost its
  inlining, and the getter has no method-initialisation check, on develop or with #90.
- **`[DebuggerDisplay]`, 0 B at High.** UnityLinker removes the attribute: neither the generated C++ nor
  `global-metadata.dat` of the High build contains `{ToString(),nq}`. At Minimal the metadata keeps the two strings.
- **`Deconstruct`, 0 B.** It is not virtual, so High stripping removes it unless it is called.

The 1 % budget was set from the first-round positioning build before any implementation, and #90 says it must be
re-measured before a gate enforces it. The cost scales with the number of closed value-type instantiations an
application prints or reads `Value` from, not with its size.
