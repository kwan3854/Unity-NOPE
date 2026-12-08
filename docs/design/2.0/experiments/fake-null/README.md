# Fake null: what C# null operators do on dead `UnityEngine.Object`s (research A, issue #121)

Status: IN PROGRESS. Sections marked (pending) are filled as measurements land.

## Question
What exactly do C#'s null-related operators do on destroyed `UnityEngine.Object`s, on missing components and on
unassigned or missing serialized references, in the Editor and in players? Which check must a generic library
(`Maybe<T>`) perform, and where does the Editor disagree with a build?

## Method
- One probe (`src/Runtime/*.cs`) evaluates every expression column on every subject row and writes one TSV row per
  cell: `target  mode  group  subject  view  expression  result  message`. `result` is the value, or
  `throws <ExceptionType>` with the first line of the message in `message`. Each cell runs in its own `try/catch`.
- The **static type** decides what C# binds `==`, `?.`, `??`, `if (x)` to, so the `view` column names it. The rows for
  concrete Unity types (`GameObject`, `Rigidbody`, `ProbeBehaviour`, ...) are evaluated in
  `Views.Unity<T>(T x) where T : UnityEngine.Object`, which binds `==` to `UnityEngine.Object.op_Equality` exactly like a
  variable of the concrete type; the `(non-generic)` views re-check that with ordinary `GameObject` / `ProbeBehaviour`
  variables.
- Scenes, prefab and the broken references are made by `src/Editor/FakeNullEditor.cs` (`Setup`), so the experiment is
  reproducible: a `RefHolder` in `FakeNullMain.unity` and in `Resources/FakeNullHolder.prefab`, with fields never
  assigned, fields whose target object was deleted before the last save, a field pointing to a `ScriptableObject`
  asset deleted from the project, a field whose YAML points at a local `fileID` that does not exist ("dangling"), and
  a `List<GameObject>` / `GameObject[]` of `{ live, deleted, never assigned }`. `results/setup-yaml-u6.txt` and
  `-u7.txt` show what each saved file contains for these fields. Both scenes are in every player build.
- Targets: batch-mode Editor in edit mode (`executeMethod`, no frames) and play mode (`EnterPlaymode`), and macOS arm64
  players, release and development, for Unity 6000.0.85f2 (Mono, IL2CPP) and 7000.0.0a23 (CoreCLR, IL2CPP).
- Costs (`src/Runtime/FakeNullBench.cs`): ns per call over a 1024-entry array (64 distinct objects), so the check
  cannot be hoisted; one sample = 2^20 calls; first pass warms up in 4 rounds with 150 ms pauses (CoreCLR tiering);
  3 passes x 11 samples, min and median. The `ref null check` case is the loop itself.

## How to reproduce
```bash
cd docs/design/2.0/experiments/fake-null
./setup.sh 6000.0.85f2 && ./setup.sh 7000.0.0a23          # throwaway projects in work/ and work-u7/
./run-editor.sh 6000.0.85f2 edit; ./run-editor.sh 6000.0.85f2 play
./run-editor.sh 7000.0.0a23 edit; ./run-editor.sh 7000.0.0a23 play
for c in release dev; do
  ./build-player.sh 6000.0.85f2 mono $c;    ./run-player.sh 6000.0.85f2 mono $c bench
  ./build-player.sh 6000.0.85f2 il2cpp $c;  ./run-player.sh 6000.0.85f2 il2cpp $c bench
  ./build-player.sh 7000.0.0a23 coreclr $c; ./run-player.sh 7000.0.0a23 coreclr $c bench
  ./build-player.sh 7000.0.0a23 il2cpp $c;  ./run-player.sh 7000.0.0a23 il2cpp $c bench
done
python3 summarize.py                                        # results/matrix.tsv and results/summary.md
```

## Environment
(pending)

## Results
(pending)

## Implementation (cited)
Sources: UnityCsReference at the exact tags `6000.0.85f2` and `7000.0.0a23`,
`Runtime/Export/Scripting/UnityEngineObject.bindings.cs`
(https://github.com/Unity-Technologies/UnityCsReference/blob/6000.0.85f2/Runtime/Export/Scripting/UnityEngineObject.bindings.cs,
https://github.com/Unity-Technologies/UnityCsReference/blob/7000.0.0a23/Runtime/Export/Scripting/UnityEngineObject.bindings.cs,
accessed 2026-12-08). The reference source is the **Editor** build; the player variants were read from the installed
DLLs with `monodis` (`monodis` from Mono 6.12.0.162; output not committed):
Editor `Unity.app/Contents/Managed/UnityEngine/UnityEngine.CoreModule.dll` (6000.0.85f2) and
`Unity.app/Contents/Resources/Scripting/Managed/UnityEngine/UnityEngine.CoreModule.dll` (7000.0.0a23); players
`PlaybackEngines/MacStandaloneSupport/Variations/{mono,il2cpp,coreclr}/Managed/UnityEngine.CoreModule.dll`.
There is one managed CoreModule per backend, shared by development and release players.

| | Unity 6000.0.85f2 Editor | Unity 6000.0.85f2 players (Mono, IL2CPP) | Unity 7000.0.0a23 (Editor = CoreCLR = IL2CPP players) |
|---|---|---|---|
| link to the native object | `IntPtr m_CachedPtr` + `int m_InstanceID` + `string m_UnityRuntimeErrorString` (L86-90) | `m_CachedPtr` only; the instance ID is read from native memory | `EntityId m_EntityId` only (L154); the native pointer is looked up in `EntityIdStore` on every use (L224-235); `m_UnityRuntimeErrorString` (L156-159) Editor only |
| `operator ==` / `!=` (L666/668; U7 L1170/1172) | `CompareBaseObjects(x, y)` | same | same |
| `CompareBaseObjects` (L135-146; U7 L303-314) | both null: true; one null: `!IsNativeObjectAlive(other)`; else `m_InstanceID` equality | else **reference** equality (`ceq`) | else `GetEntityId()` equality |
| `IsNativeObjectAlive` (L154-178; U7 L316-337) | `m_CachedPtr != 0`, else `false` for `MonoBehaviour`/`ScriptableObject`, else icall `DoesObjectWithInstanceIDExist` | `m_CachedPtr != 0` only | `EntityIdStore` lookup + `IsInstanceOf` type check; else data-component check; else `false` for MB/SO; else icall `DoesObjectWithEntityIdExist` (the same IL in Editor and both players, although the comment at L333-335 says "only the editor does this last step") |
| `Equals(object)` (L118-127; U7 L285-296) | non-`Object` non-null argument: false; else `CompareBaseObjects(this, other)` | same | same |
| `implicit operator bool` (L130-133; U7 L298-301) | `!CompareBaseObjects(x, null)` | same | same |
| `GetHashCode` (L110-116; U7 L277-283) | `m_InstanceID` | `object.GetHashCode()` (IL) | `GetEntityId().GetHashCode()` |
| `GetInstanceID` (L101-107; U7 L273-275) | `m_InstanceID` (main thread only) | `m_CachedPtr == 0 ? 0 : *(int*)(m_CachedPtr + offset)` (IL) | `[Obsolete(error: true)]`, use `GetEntityId()` |
| touching a dead object (`x.name`, ...) | `TryThrowEditorNullExceptionObject`: `MissingReferenceException`, or the exception type named in `m_UnityRuntimeErrorString` (`UnassignedReferenceException`, `MissingComponentException`) (U6 L812; U7 L1621-1647) | the same method is **empty** in the player DLL (IL), so `ThrowHelper.ThrowNullReferenceException` throws a plain `NullReferenceException()` | same split: Editor builds the typed exception, the CoreCLR and IL2CPP player DLLs have an empty `TryThrowEditorNullExceptionObject` and throw `NullReferenceException()` |
| fake-null wrappers | created by native code | none | `CreateFakeNullWrapper` (L479-492, Editor DLL only): an uninitialised wrapper with `m_EntityId` = `None` (unassigned) or the dangling id, plus the error string |

Neither version implements `IEquatable<T>` on `UnityEngine.Object` (the class extends `System.Object` directly in all six
DLLs).

## Rules for a library
(pending)
