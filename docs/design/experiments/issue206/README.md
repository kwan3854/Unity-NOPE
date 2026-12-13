# #206: the web-request adapter from one template

#147's `UnityWebRequest` adapter had its async methods (`GetText`, `GetBytes`, `Send`) in two hand-written files,
`NopeWebRequest.UniTask.cs` and `NopeWebRequest.Awaitable.cs`. #101's generator could not write them: every generated
`#if` carried its backend's condition only, and the adapter also needs `NOPE_WEBREQUEST_SUPPORT`. So `HandWritten.cs`
listed the two files, and a twin check (`Twin.cs`) compared them with each other.

#206 adds one template directive, `@condition SYMBOL`. Every generated `#if` of the file then opens with
`SYMBOL && <backend condition>`, and the backend condition is put in parentheses when it is not one symbol (Backend.cs,
`Backend.Within`). The template [`Unity/NopeWebRequest.template`](../../../../dotnet/tools/AsyncOverloads/Templates/Unity/NopeWebRequest.template)
holds the three methods once, and the generator writes them for both backends at the end of
`Packages/Unity-NOPE/Runtime/Core/Unity/NopeWebRequest.cs`. The two files and their `.meta` files are gone, and so are
`Twin.cs`, the twin check and the last entries of `HandWritten.cs`. `check` refuses a hand-written backend `#if` in
every runtime file now, with no exception.

The generator refuses:
- a second `@condition`;
- an `@condition` after the first `@block` (it applies to every `#if` of the file);
- a value that is not one C# symbol, and `true` or `false`;
- a symbol that a backend condition reads (`NOPE_UNITASK`, `NOPE_AWAITABLE`; `Backend.AllSymbols`): every generated
  `#if` already has its backend's condition.

`BuildRegions` keys its regions with the same `Template.ConditionOf(backend)` that writes the `#if`s, and a tool test
compares each generated marker line with that key.

## Why one file

The generated pairs come after the hand-written code of `NopeWebRequest.cs`. A file of their own does not build:
- the usings a pair needs (`System`, `System.Threading`, `UnityEngine.Networking`, …) would have to sit outside the
  pairs, in an `#if NOPE_WEBREQUEST_SUPPORT` of their own. In the "modules only" build (the module on, no backend),
  nothing in that file uses them, and IDE0005 (unused usings) is an error under `TreatWarningsAsErrors`;
- moving them into the namespace breaks the repository's `using` placement rule (IDE0065, outside the namespace).

So the hand-written code keeps the shared usings in its `#if NOPE_WEBREQUEST_SUPPORT`, and the generated pairs follow,
each with its own `namespace` and `partial class`. A generated pair may not be nested in another `#if`. The file now
starts with the generator's two using pairs: `Cysharp.Threading.Tasks` for UniTask and `UnityEngine` for `Awaitable`.
The hand-written part dropped its own `using UnityEngine;`, which would repeat the `Awaitable` pair's (CS0105), and it
names `UnityEngine.AsyncOperation` in full in its three places.

The generated text of each method is the old file's text: the two old files were the same except for their `#if`
and one `using`, and the generated UniTask block equals the old `NopeWebRequest.UniTask.cs` from `namespace` on, byte
for byte. The doc comments and `PublicAPI.*.txt` do not change.

## How it was checked

[`prove.sh`](prove.sh) builds `NOPE.Runtime.dll` from each side's runtime, with head's build files, in the 15 define
combinations of [`issue101/prove.sh`](../issue101/prove.sh). Each combination is built twice: with Unity's modules on
(`NopeModules=true`: `NOPE_WEBREQUEST_SUPPORT` and `NOPE_JSONSERIALIZE_SUPPORT`, against the module doubles) and off.
That makes 30 builds a side. A build without the modules also runs without analyzers, as #101's set 7 does, because
the API gate's files declare the adapter's methods. Analyzers do not change the IL. Per build, the script says:
- "equal byte for byte" when the DLLs are;
- otherwise "equal in every type and method body":
  [`ildump members`](../issue203/ildump/Program.cs) writes every type (attributes, base type, generic parameters,
  interfaces, fields, method signatures) and every method body's IL with the tokens resolved to names. The two
  sorted lists of records must be equal once the numbers the compiler gives its generated types and methods are
  removed: `<GetBytesAwaitable>d__6` and `d__0` both read `d__#`, and the same holds for display classes and lambdas;
- otherwise "differs", with the records that differ, and exit code 1.

Result, base `12e6463` (#203's head) and head `a4dd7b2`: 22 builds are equal byte for byte. The other 8 are equal in
every type and method body. Those are the 8 builds with the `Awaitable` backend and the modules on, the only builds
in which the `Awaitable` methods are compiled. The old files came in this order: `NopeWebRequest.Awaitable.cs`, then
`NopeWebRequest.cs`, then `NopeWebRequest.UniTask.cs`. So the UniTask methods were already compiled after the
hand-written code, as they are now, and their builds stay byte-equal. The `Awaitable` methods moved from before the
hand-written code to after it, so their metadata rows and the compiler's numbers changed, and nothing else did. The
commits after `a4dd7b2` do not change `Packages/Unity-NOPE/Runtime/` or the build files.

**Control:** the same run against a head with one statement removed (`cancellationToken.ThrowIfCancellationRequested();`
in `GetBytesAwaitable`, commit `69c3926`, not on the branch) reports "differs" for those 8 builds and exit code 1:

```text
#15 [AWAITABLE (stub)] with modules on: DLLs differ in content
  only in base (1): == NOPE.Runtime.UnityKit.NopeWebRequest/<GetBytesAwaitable>d__#::MoveNext():Void size=253 maxstack=3
  only in head (1): == NOPE.Runtime.UnityKit.NopeWebRequest/<GetBytesAwaitable>d__#::MoveNext():Void size=242 maxstack=3
...
30 builds: 22 equal byte for byte, 0 equal in every type and method body, 8 differ
```

**Tests and gates:**
- Mutants KW24 to KW28 name the file `Unity/NopeWebRequest.cs` now (the regions stay). KW22's anchor names
  `UnityEngine.AsyncOperation`. `BehaviorMutants --check` finds every mutant.
- The two `baseline.json` entries moved to `Unity/NopeWebRequest.cs` with the same numbers, each declaring
  `movedFrom`. The Ratchet rule for that is in [docs/testing](../../../testing/README.md#gates), "Moving code to another
  file".
- The adapter tests run in the Unity jobs, as before.

## Rerun

From anywhere in the repository (needs git, python3 and a .NET 9 SDK; several minutes):

```sh
docs/design/experiments/issue206/prove.sh                 # base: merge base of origin/develop and HEAD; head: HEAD
docs/design/experiments/issue206/prove.sh <base> <head>
```

While #203 (#266) is not merged, give #203's head as the base: the merge base with develop would also count #203's
changes.

## Output

macOS 26.4.1 arm64, .NET SDK 9.0.202, 2026-12-13, base `12e6463` and head `a4dd7b2`:

```text
#1 [no defines, no modules] with modules on: equal byte for byte
#2 [no defines, no modules] with modules off: equal byte for byte
#3 [modules only] with modules on: equal byte for byte
#4 [modules only] with modules off: equal byte for byte
#5 [UNITASK] with modules on: equal byte for byte
#6 [UNITASK] with modules off: equal byte for byte
#7 [UNITASK + SYNC_FAST_PATH] with modules on: equal byte for byte
#8 [UNITASK + SYNC_FAST_PATH] with modules off: equal byte for byte
#9 [UNITASK + ENABLE_MONO] with modules on: equal byte for byte
#10 [UNITASK + ENABLE_MONO] with modules off: equal byte for byte
#11 [UNITASK + ENABLE_IL2CPP] with modules on: equal byte for byte
#12 [UNITASK + ENABLE_IL2CPP] with modules off: equal byte for byte
#13 [UNITASK + SYNC_FAST_PATH, no modules] with modules on: equal byte for byte
#14 [UNITASK + SYNC_FAST_PATH, no modules] with modules off: equal byte for byte
#15 [AWAITABLE (stub)] with modules on: DLLs differ; equal in every type and method body (745 records) once the compiler's numbers are removed
#16 [AWAITABLE (stub)] with modules off: equal byte for byte
#17 [AWAITABLE (stub) + ENABLE_MONO] with modules on: DLLs differ; equal in every type and method body (745 records) once the compiler's numbers are removed
#18 [AWAITABLE (stub) + ENABLE_MONO] with modules off: equal byte for byte
#19 [AWAITABLE (stub) + ENABLE_IL2CPP] with modules on: DLLs differ; equal in every type and method body (745 records) once the compiler's numbers are removed
#20 [AWAITABLE (stub) + ENABLE_IL2CPP] with modules off: equal byte for byte
#21 [AWAITABLE (double)] with modules on: DLLs differ; equal in every type and method body (745 records) once the compiler's numbers are removed
#22 [AWAITABLE (double)] with modules off: equal byte for byte
#23 [AWAITABLE (double) + SYNC_FAST_PATH] with modules on: DLLs differ; equal in every type and method body (745 records) once the compiler's numbers are removed
#24 [AWAITABLE (double) + SYNC_FAST_PATH] with modules off: equal byte for byte
#25 [UNITASK + AWAITABLE] with modules on: DLLs differ; equal in every type and method body (1275 records) once the compiler's numbers are removed
#26 [UNITASK + AWAITABLE] with modules off: equal byte for byte
#27 [UNITASK + AWAITABLE + SYNC_FAST_PATH] with modules on: DLLs differ; equal in every type and method body (1305 records) once the compiler's numbers are removed
#28 [UNITASK + AWAITABLE + SYNC_FAST_PATH] with modules off: equal byte for byte
#29 [UNITASK + AWAITABLE + ENABLE_IL2CPP] with modules on: DLLs differ; equal in every type and method body (1305 records) once the compiler's numbers are removed
#30 [UNITASK + AWAITABLE + ENABLE_IL2CPP] with modules off: equal byte for byte
30 builds: 22 equal byte for byte, 8 equal in every type and method body, 0 differ
```
