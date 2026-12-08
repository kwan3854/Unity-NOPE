# Unity serialization and Inspector rules for optional / result shapes

Status: complete for the scope below (Editors 6000.0.85f2, 6000.3.30f1, 7000.0.0a23; players 6000.0.85f2 and 7000.0.0a23).

## Question
What can Unity's serializer and Inspector do with the shapes a `Maybe<T>` / `Result<T,E>` library would use, on Unity
6000.0.85f2, 6000.3.30f1 and 7000.0.0a23? Can one generic `[Serializable] struct Maybe<T>` with `[SerializeField]`
fields be an Inspector-editable optional, with one `PropertyDrawer` for the open generic type?

## Method
All facts about Unity come from a throwaway project per Editor version, driven in batch mode:

- `template/Runtime/Shapes.cs`: every shape under test (`Opt<T>`, `ROpt<T>` readonly struct, `PropOpt<T>`
  `[field: SerializeField] {get; private set;}`, `InitOpt<T>` `{get; init;}`, `GetOnlyOpt<T>` `{get;}`, `Res<T,E>`,
  records, `Box<T>`, `[SerializeReference]` types, drawer-test types).
- `template/Runtime/HolderFields.cs.txt`: one field list; `setup.sh` generates `ProbeSO` (ScriptableObject) and
  `ProbeMB` (MonoBehaviour) from it so both hosts carry exactly the same fields.
- `template/EngineFree/`: an assembly with `"noEngineReferences": true` (public-field `EfOpt<T>`, and `EfCondOpt<T>`
  whose private fields carry a home-made `UnityEngine.SerializeField` polyfill attribute).
- `template/Package/`: an embedded UPM package `com.serprobe.pkg` with `PkgOpt<T>` in its runtime assembly and the
  drawers in its Editor assembly; user drawers in `template/Editor/Drawers.cs` try to override them.
- `template/Editor/Probe.cs`, phase 1 (`Probe.Write`): fills a ScriptableObject asset and a prefab, partly through
  `SerializedProperty` + `ApplyModifiedPropertiesWithoutUndo`, saves, dumps every visible `SerializedProperty`
  (`props-*.tsv`), copies the YAML (`yaml-*.txt`), reloads (`ImportAsset(ForceUpdate)` + `Resources.UnloadAsset` +
  `LoadAssetAtPath`), deletes YAML lines to simulate a newly added field, renames a `[SerializeReference]` class in
  the YAML, runs the JSON probe (`template/Runtime/JsonProbe.cs`, same code as in players), prefab-override and
  multi-object probes, and the drawer probe. Then it opens an `EditorWindow` with an `InspectorElement` and bound
  `PropertyField`s, waits editor frames and exits by itself.
- Phase 2 (`Probe.Read`) is a second Editor process that only loads the saved assets.
- Drawer selection is verified by execution: every probe drawer returns its own height and logs each call
  (`DrawerLog`). The probe records, per property: the static field type (`ScriptAttributeUtility.GetFieldInfoFromProperty`,
  internal, via reflection), `ScriptAttributeUtility.GetDrawerTypeForType`, `ScriptAttributeUtility.GetHandler(prop).propertyDrawer`,
  `EditorGUI.GetPropertyHeight` (public IMGUI path) with the drawer calls it caused, `EditorGUI.PropertyField` inside a
  GUI frame opened through the internal `GUIUtility.BeginGUI` (fails, see section 6), and a `PropertyField.BindProperty`
  without a panel. The window test then renders the same properties for real: an `EditorWindow` whose `OnGUI` calls
  `EditorGUILayout.PropertyField` for each path (driven by `Repaint()` and `SendEvent(EditorGUIUtility.CommandEvent(..))`),
  and an `EditorWindow` holding an `InspectorElement` plus bound `PropertyField`s (UI Toolkit); both count drawer calls
  for 60 editor frames (`probe-uitk.tsv`).
- `template/Runtime/PlayerCheck.cs` + `template/Editor/BuildScript.cs`: a scene with `PlayerHolder` and a `PlayerSO`
  asset, built as a release macOS arm64 player; the player prints what it deserialised and runs the JSON probe.

## How to reproduce
```
./setup.sh <version>                      # optional, the run scripts call it
./run-editor.sh 6000.0.85f2               # phase 1 + phase 2, results/<version>/
./run-editor.sh 6000.3.30f1
./run-editor.sh 7000.0.0a23
./build-player.sh 6000.0.85f2 IL2CPP Minimal
./build-player.sh 6000.0.85f2 IL2CPP High
./build-player.sh 7000.0.0a23 IL2CPP Minimal
./build-player.sh 7000.0.0a23 CoreCLR Minimal
./verify-engine-free.sh                   # engine-free shapes compile with the plain .NET SDK
./cross-version.sh 6000.0.85f2 7000.0.0a23   # a Unity 6 asset opened in Unity 7 (needs both run-editor runs)
./cross-version.sh 7000.0.0a23 6000.0.85f2   # and back
./cross-version.sh 7000.0.0a23 6000.3.30f1
```
Generated projects, logs and builds go to `work/` (Unity 6.x) and `work-u7/` (Unity 7), both git-ignored. No third-party
code or package is used.

## Environment
- Machine: Apple M4 Max, 16 cores, 64 GB, macOS 26.4.1 (arm64); about 14 other agents ran Unity/dotnet at the same
  time (this experiment measures behaviour, not time).
- Editors (batch mode): 6000.0.85f2 (`Mono 6.13.0 (explicit/31fc4219)`), 6000.3.30f1 (`Mono 6.13.0 (explicit/c4940ce5)`),
  7000.0.0a23 (`.NET 10.0.10-dev`, CoreCLR). Values from the header line of every `results/<version>/probe-*.tsv`.
- C# language version: 6000.0.85f2 and 6000.3.30f1 pass `-langversion:9.0` (measured:
  `work/<version>/Library/Bee/artifacts/*/SerProbe.rsp`), so no `record struct`; Unity 7 sets `<UnityRuntimeLangVersion>latest</UnityRuntimeLangVersion>` with `net10.0`
  (measured: `Library/MSBuild/UnityProps/Common/TargetFramework.props`; Roslyn 5.6.0 of the bundled SDK 10.0.303,
  whose `-langversion:?` lists 14.0 as the default, per the sibling experiment file
  `../csharp-language/results/compilers.txt`).
- Phase 1 runs `-batchmode` without `-nographics` (an `EditorWindow` needs a panel); phase 2 runs `-batchmode -nographics`.
- Players: see the player table (section 7) for backend, stripping and code-generation settings.
- Disk: the shared disk was at 99 % during the runs; one 6000.3.30f1 run failed with `IOException: Disk full` and was
  repeated (see "What failed").

## Results

Raw files: `results/<version>/probe-write.tsv` (phase 1), `probe-read.tsv` (phase 2), `probe-uitk.tsv` (window test),
`props-SO.tsv` / `props-MB.tsv` (every visible `SerializedProperty`), `yaml-*.txt` (saved assets),
`editorjson-ProbeSO.json`, `jsonutility-ProbeSO.json`, `editor-log-excerpt.txt` (console lines that matter).
Command for all of them: `./run-editor.sh <version>`.

### 1. What survives an asset round trip (measured, all three Editors)
Values set in C# or through `SerializedProperty`, saved, reloaded in the same process and again in a fresh Editor
process (phase 2). ScriptableObject and MonoBehaviour-in-prefab gave identical results; phase 2 equals the in-process
reload on every line (`diff` of `RELOAD-SO` vs `READ-SO`, `RELOAD-MB` vs `READ-MB`: no difference apart from the
in-process diagnostic line `same managed instance after unload False`). 6000.0.85f2,
6000.3.30f1 and 7000.0.0a23 agree on every row unless a version is named.

| Shape (field type) | Written | After reload | Note |
|---|---|---|---|
| `Opt<int>` `Opt<float>` `Opt<string>` `Opt<Vector3>` `Opt<MyEnum>` | Some(..) | same | YAML `a_int: {hasValue: 1, value: 42}` (block style) |
| `Opt<GameObject>`, `Opt<MyScriptableObject>` | Some(asset) | same | `value: {fileID: .., guid: .., type: 3}` |
| `Opt<MySerializableClass>`, `Opt<MySerializableStruct>` | Some(..) | same | |
| `Opt<Opt<int>>`, `Opt<int>[]`, `List<Opt<int>>`, `Opt<List<int>>`, `Opt<int[]>`, `Opt<AnimationCurve>` | | same | all round trip |
| `Opt<T>` inside a `[Serializable]` class and struct | | same | |
| `Opt<...11 levels...<int>>` (int at property depth 11) | Some^11(11) | same | no depth cut at 11 levels of non-recursive nesting |
| `[Serializable] class Node { int v; Node next; }` chain of 15 | 15 nodes | **1 node** | `next` is not serialized at all (absent from YAML and `SerializedObject`), no console warning |
| `[SerializeField] private Opt<int>` | Some(77) | same | |
| `Opt<string>` = Some(null) | | **Some("")** | null string becomes "" (already after `ApplyModifiedProperties`) |
| `Opt<GameObject>` = Some(null) | | **Some(fake-null)** | Editor: `value == null` but not `ReferenceEquals(null)` |
| `default(Opt<MySerializableClass>)` | None(null) | **None(Cls{a=0,s=""})** | the hidden value becomes a default instance |
| `default(Opt<int[]>)` | None(null) | **None([])** | |
| `default(Opt<int>)` (field never assigned) | None(0) | None(0) | `default` round-trips as None |
| `readonly struct ROpt<T>` with `[SerializeField] readonly` fields | Some(5) | **None(0)** | fields not serialized, nothing in YAML, no warning |
| `[field: SerializeField] T Value { get; private set; }` | Some(5) | same | YAML keys `<HasValue>k__BackingField`, `<Value>k__BackingField` |
| `[field: SerializeField] T Value { get; init; }` | Some(5) | **None(0)** | init-only backing field is `readonly`: not serialized |
| `[field: SerializeField] T Value { get; }` | Some(5) | **None(0)** | not serialized |
| `CondOpt<T>`: private fields with `#if UNITY_5_3_OR_NEWER [SerializeField]` | Some(5) | same | |
| `EfOpt<T>` in a `noEngineReferences` assembly, `[System.Serializable]` + public fields | Some(5) | same | engine-free and serializable |
| `EfCondOpt<T>`: private fields + home-made `UnityEngine.SerializeField` attribute in the engine-free assembly | Some(5) | **None(0)** | the serializer does not accept a look-alike attribute |
| C: private field, `[NonSerialized]`, `static`, `const`, property, `public readonly`, `[SerializeField] readonly`, `protected`, `internal` | | not serialized | back to the field initialiser value |
| C: `[SerializeField] private int`, `[field: SerializeField] int P { get; set; }` | | serialized | |
| `int?`, `Vector3?`, `Nullable<MySerializableStruct>` | 5 / (1,1,1) / St | **null** | not serialized, no property, no warning |
| `(int, string)` field | (1, t) | **(0, )** | not serialized as a field (but see JSON: top-level works) |
| `KeyValuePair<int,string>` | | **default** | not serialized |
| `public Dictionary<int,string>` (no attribute) | | **null** | not serialized on any version |
| `[SerializeField] Dictionary<int,string>`, `[SerializeField] Dictionary<string, Opt<int>>` | | 6000.0 / 6000.3: **null**; 7000.0.0a23: **kept** | Unity 7 YAML: a sequence of `- key: .. value: ..`; SerializedProperty: array of `SerializedKeyValue`2`; also loads in Unity 7 players (section 7) |
| `[Serializable] record RecClass { public int a; public string b; }` | | same | |
| `[Serializable] record RecPos(int A, string B)` (positional) | (2, p) | **(0, null)** | init-only properties: not serialized |
| `[Serializable] record RecProp { [field: SerializeField] int A { get; set; } }` | | same | |
| `[Serializable] record struct RecStruct { public int a; ... }` (Unity 7 only) | | same | |
| `[Serializable] record struct RecStructPos(int A, string B)` (Unity 7 only) | (5, sp) | **(0, null)** | compiler-generated backing fields have no `[SerializeField]` |
| `Box<int>` (generic class) | | same | |
| `Res<int,string>`, `Res<GameObject,MyErrorEnum>` | | same | |

Measured with `./run-editor.sh <version>`; rows from `BEFORE-SO`, `RELOAD-SO`, `READ-SO` in `probe-write.tsv` / `probe-read.tsv`.

### 2. `[SerializeReference]` (measured, all three Editors)
| Case | After reload | YAML |
|---|---|---|
| interface field = null | null | `e_null: {rid: -2}` plus a `references` entry `{rid: -2, type: {class: , ns: , asm: }}` |
| interface field = plain class | same | `rid: <64-bit id>` + `references: version: 2, RefIds: [...]` |
| generic class `Box<int>` / `Box<string>` / `SomeRef<int>` | same | Unity 6: `class: 'Box`1[[System.Int32, mscorlib]]'`; Unity 7: `class: 'Box`1[[System.Int32, System.Private.CoreLib]]'` |
| `object` field = class | same | |
| `object` field = boxed `int` 5 | **0** | `type: {class: Int32, ns: System, asm: mscorlib}` (Unity 7: `System.Private.CoreLib`), `data:` empty: value silently lost |
| interface field = boxed `struct StructThing {int x}` | same (x=6) | works although the Scripting API says value types are not supported |
| abstract-class field | same | |
| `List<IThing>` `[ThingA, null, Box<string>, null]` | same | nulls are `rid: -2` |
| two fields, one instance | same instance after reload (`ReferenceEquals` true) | one `rid` |
| `IOptional` "None = null, Some = SomeRef<int>" | None→null, Some→SomeRef{10} | this is the only native "no value" encoding |
| `object` field = instance of a class **without** `[Serializable]` (`EfPlainClass2`, nobody opts it in) | **same** (x=8) on all three | serialized normally. Console: 6000.0.85f2 nothing; 6000.3.30f1 and 7000.0.0a23 `The type SerProbe.EngineFree SerProbe.EngineFree.EfPlainClass2 is being serialized by [SerializeReference], but is missing the [Serializable] attribute. To suppress this warning add [Serializable] or use [MakeSerializable].` (`work*/logs-<version>/phase1-write.log`). The Scripting API says the value "Must be an instance of a custom class, with the [Serializable] attribute" (cited below) |
| same, class opted in with `[assembly: MakeSerializable(typeof(EfPlainClass))]` from the `SerProbe` assembly (compiled on 6000.3+ only) | same (x=7) | no warning on 6000.3.30f1 / 7000.0.0a23: in these versions the attribute only silences the warning |
| abstract base without `[Serializable]`, concrete `[Serializable]` subclass (`ConcreteThing : AbstractThing`) | same | 7000.0.0a23 only: warning `... ConcreteThing is being serialized by [SerializeReference], but its parent type ... AbstractThing is missing the [Serializable] attribute`; 6000.x silent |
| type renamed in YAML (`MissingSoon` → `MissingSoonRenamed`) | field null; `HasManagedReferencesWithMissingTypes` = True; console: `Missing types referenced from component ProbeSO on game object ProbeSO: SerProbe.MissingSoonRenamed, SerProbe (1 object)` | data `z: 8` kept after an unrelated edit + save; renaming back restores `MissingSoon{z=8}` |

A plain (non-`[SerializeReference]`) field of a class without `[Serializable]` (`EfPlainClass d_efPlainOptedIn`,
`EfPlainClass2 d_efPlainControl`) is not serialized on any version, with or without `MakeSerializable` (reload: null).
Cited: SerializeReference Scripting API,
https://docs.unity.com/en-us/engine/6000.0/script-reference/unityengine/serializereference (accessed 2026-12-08): value
rules "Must be an instance of a custom class, with the [Serializable] attribute", "Must not be a C# Value type";
missing types: "Unity replaces the instance with null, but the serialized information is preserved".
MakeSerializableAttribute, https://docs.unity.com/en-us/engine/7000.0/script-reference/unityengine/makeserializableattribute
(accessed 2026-12-08): "It only affects objects serialized with [SerializeReference]".

### 3. Defaults and newly added fields (measured, all three Editors)
| Case | Result |
|---|---|
| `ScriptableObject.CreateInstance<ProbeSO>()` | `Opt<int>` fields None(0); `f_initSome = new Opt<int>(5)` gives Some(5) |
| field missing from the YAML (lines deleted: simulates adding `Opt<int>` to an existing asset/prefab), with initialiser | **Some(5)**: the initialiser value, for SO and for prefab, also in phase 2 |
| same, without initialiser | None(0) |
| `Opt<string> f = new Opt<string>("init")` missing from YAML | Some("init") |
| `default(Opt<T>)` saved and reloaded | None (see table 1 for the hidden value of class/array `T`) |

### 4. JSON (measured; identical in all three Editors unless noted)
Same code (`template/Runtime/JsonProbe.cs`) in Editors and players. Raw: `JSON` lines of `probe-write.tsv`.

| Call | Result |
|---|---|
| `ToJson(new Opt<int>(5))` (top level) | `{"hasValue":true,"value":5}` |
| `ToJson(default(Opt<int>))` | `{"hasValue":false,"value":0}` |
| `ToJson(new Opt<string>(null))` | `{"hasValue":true,"value":""}` |
| `ToJson(new Opt<MySerializableClass>(null))` | `{"hasValue":true,"value":{"a":0,"s":""}}` |
| `ToJson(new Opt<GameObject>(null))` | `{"hasValue":true,"value":{"instanceID":0}}` |
| `ToJson(ROpt / InitOpt / GetOnlyOpt Some(5))` | `{}` |
| `ToJson(PropOpt Some(5))` | `{"<HasValue>k__BackingField":true,"<Value>k__BackingField":5}` |
| `ToJson(Res<int,string>.Ok(1))` | `{"ok":true,"value":1,"error":""}` |
| `ToJson((object)(int?)5)`, `KeyValuePair`, `Dictionary`, `List<int>`, `int[]` (top level) | `{}` (no error) |
| `ToJson((1,"a"))` (top-level ValueTuple) | `{"Item1":1,"Item2":"a"}` (but a tuple field is not serialized) |
| `FromJson<Opt<int>>("{}")` | None(0), no error |
| `FromJson<Opt<int>>("{\"value\":7}")` | **None(7)** |
| `FromJson<Opt<int>>("{\"hasValue\":true}")` | **Some(0)**: a missing `value` is silently default |
| `FromJson<Opt<int>>("{\"hasValue\":\"yes\",\"value\":\"x\"}")` | None(0), no error |
| `FromJson<Opt<int>>("{\"HasValue\":true,\"Value\":5}")` (other case) | None(0), no error |
| `FromJson<Opt<int>>("")` / `(null)` | `NullReferenceException` (message ends with a period on 7000.0.0a23 and in all players, not on the 6000.x Editors) |
| `FromJson<Opt<int>>("null")` / `("[1]")` | `ArgumentException: JSON must represent an object type.` |
| `FromJson<Opt<int>>("not json")` / truncated | `ArgumentException: JSON parse error: Invalid value.` |
| `FromJson<Opt<string>>("{\"hasValue\":true}")` | Some(null) (vs Some("") after an asset round trip) |
| `FromJson<Opt<string>>("{\"hasValue\":true,\"value\":null}")` | Some("") |
| `FromJson<Opt<MySerializableClass>>("{\"hasValue\":true}")` | Some(Cls{a=0,s=null}) |
| `FromJson<Opt<int[]>>("{\"hasValue\":true}")` | Some(null) |
| `FromJson<ROpt/InitOpt/GetOnlyOpt>` | None(0) (fields never written) |
| `FromJson(json, typeof(Opt<>).MakeGenericType(typeof(long)))` | Some(9) (all Editors and all players, section 7) |
| `FromJsonOverwrite("{\"inner\":{\"value\":9}}", OptInClass{inner=Some(1)})` | inner Some(9): missing fields keep the old value |
| `[SerializeReference]` inside a JSON DTO | `"sr":{"rid":1000},"references":{"version":2,"RefIds":[...]}`; the type string contains `mscorlib` (Unity 6) or `System.Private.CoreLib` (Unity 7) |
| `EditorJsonUtility.ToJson(Opt<GameObject>)` | `{"fileID":..,"guid":..,"type":3}`; `JsonUtility` writes `{"instanceID":..}` (Unity 7 ids are 64-bit, e.g. 3298534909445) |

### 5. Prefab overrides and multi-object editing (measured, all three Editors)
`SerializedProperty` exposes `a_int`, `a_int.hasValue`, `a_int.value` as separate properties with their own
`prefabOverride` flags. After setting only `a_int.value` = 99 on an instance: `a_int` True, `a_int.value` True,
`a_int.hasValue` False; the modification stored is `propertyPath: a_int.value, value: 99`. Setting only
`a_string.hasValue` = false gives the instance None("hello"); when the prefab asset later changes the value, the
instance shows **None("changed-in-prefab")**: the two halves are overridden independently.
`RevertPropertyOverride(a_int)` reverts both children. `[SerializeReference]` overrides are stored as
`managedReferences[<rid>].a`. Multi-object: with Some(1) and None selected, `hasMultipleDifferentValues` is True on
the parent and both children; setting only `.value` = 7 on both yields `Some(7) / None(7)`.

### 6. PropertyDrawer for the open generic type (measured by execution)
`[CustomPropertyDrawer(typeof(Opt<>))]`, one drawer class, no closed registrations. Columns: what Unity resolved
(`GetDrawerTypeForType`, `GetHandler(...).propertyDrawer`, both internal, via reflection) and which drawer actually ran
(each drawer returns its own height from `GetPropertyHeight`, and logs `CreatePropertyGUI` calls in the UI Toolkit
window).

| Property | Static type | IMGUI drawer (height) | UI Toolkit `CreatePropertyGUI` in an `EditorWindow` |
|---|---|---|---|
| `a_int`, `a_float`, `a_string`, `a_go`, `a_so`, `a_class`, `a_struct`, `a_curve`, `a_private` | `Opt<..>` | OptDrawer (101) | OptDrawer |
| `a_optOpt` and `a_optOpt.value` | `Opt<Opt<int>>`, `Opt<int>` | OptDrawer for both | OptDrawer for both |
| `a_array` (the array itself) | `Opt<int>[]` | none (18) | ListView |
| `a_array.Array.data[0]`, `a_list.Array.data[0]` | `Opt<int>` | OptDrawer | OptDrawer for each element |
| `a_inClass.inner`, `a_inStruct.inner`, `a_deep11` | `Opt<..>` | OptDrawer | OptDrawer |
| `dr_optB` (`[CustomPropertyDrawer(typeof(OptB<>), true)]`) | `OptB<int>` | OptBDrawer | OptBDrawer |
| `dr_closedInt` / `dr_closedString` (drawer only for `OptClosed<int>`) | | closed drawer / none | closed drawer / Foldout |
| `dr_gbox` / `dr_intGBox : GBox<int>` (drawer `(typeof(GBox<>), true)`) | | GBoxDrawer / GBoxDrawer | same |
| `dr_gboxNC` / `dr_intGBoxNC : GBoxNC<int>` (drawer `typeof(GBoxNC<>)`, no `useForChildren`) | | GBoxNCDrawer / **none** | same |
| `dr_pkgInt` (`PkgOpt<int>`, drawer in the package's Editor assembly) | | PkgOptDrawer | PkgOptDrawer |
| `dr_pkgString` (user drawer for closed `PkgOpt<string>`) | | **user** drawer | user drawer |
| `dr_pkg2Int` (package and user both register `typeof(PkgOpt2<>)`) | | 6000.0 / 6000.3: **package**; 7000.0.0a23: **user** | same split |
| `b_readonlyStruct` (no serializable children) | | none | empty `PropertyField` (0 children) |
| `e_generic` (`[SerializeReference] IThing` holding `Box<int>`) | | none | Foldout |
| `d_dictOptSF` (Unity 7) | `Dictionary<string,Opt<int>>` | `DictionaryDrawer` (built-in) | `DictionaryView`; no OptDrawer call for the values was observed in 60 frames |

- `PropertyField.BindProperty` on an element that is not in a panel created nothing and called no drawer (all versions).
- `EditorGUI.PropertyField` called outside `OnGUI`, even inside the internal `GUIUtility.BeginGUI`, throws
  `ArgumentException: You can only call GUI functions from inside OnGUI.`; the IMGUI column therefore rests on
  `EditorGUI.GetPropertyHeight` (public API that runs the drawer), on the handler lookup, and on a real `OnGUI`.
- Real `OnGUI` (`EditorGUILayout.PropertyField` in an `EditorWindow`, measured in `probe-uitk.tsv`, lines `IMGUI`):
  the window received `Layout`, `repaint` and `ExecuteCommand` events (6000.0.85f2: 7/5/2, 6000.3.30f1: 6/4/2,
  7000.0.0a23: 6/4/2) and every drawer in the table ran its `OnGUI` once per event (for example
  `OptDrawer.OnGUI@a_int x12`), including nested `a_optOpt.value` and the ten inner levels of `a_deep11` (drawn by
  the drawer's own `EditorGUI.PropertyField(value)` call). The properties without a drawer in the table
  (`dr_closedString`, `dr_intGBoxNC`) produced no drawer call: same resolution as the height/handler columns.
- UI Toolkit: every `Opt<..>` property got `OptDrawer.CreatePropertyGUI` (`hits right after Bind()` = 9 in all
  versions, 35-37 distinct paths after 60 frames, which took 3.5-8.1 s). On 6000.0.85f2 the elements of the `a_array` `ListView`
  inside the `InspectorElement` had not been created within the 60 frames; the separately bound
  `a_array.Array.data[0]` field used OptDrawer.

Cited: the lookup order in `UnityCsReference/Editor/Mono/Inspector/Core/ScriptAttributeGUI/ScriptAttributeUtility.cs`
is the same at tags 6000.0.85f2 and 6000.3.30f1 (identical line numbers, 125-330) and 7000.0.0a23 (shifted by 26-27
lines: 151-357; line numbers below are 6000.0.85f2 with 7000.0.0a23 in brackets): `GetDrawerTypeForType` (157 [184]) walks the type
and its base types; for each it first looks up the exact type, then, `if (currentType.IsGenericType)`, the
`GetGenericTypeDefinition()` (`TryGetDrawerTypeForTypeFromCache`, lines 266-278 [293-305]); base types only match
drawers registered with `useForChildren` (`editorForChildClasses`, lines 304-314 [331-341]). Drawers for one key are
kept in a list built from `TypeCache.GetTypesDerivedFrom<GUIDrawer>()` (line 125 [151]) and `TryFindDrawers` takes the
first one without a render-pipeline restriction (`regularDrawer ??= drawerContainer`, line 330 [357]). Inference: which of two drawers for the same
open type wins depends on `TypeCache` enumeration order, which is not specified; that matches the measured flip
between Unity 6 and Unity 7. The Scripting API page for the `CustomPropertyDrawer` constructor
(https://docs.unity.com/en-us/engine/6000.0/script-reference/unityeditor/custompropertydrawer/ctor, accessed
2026-12-08) documents `type` and `useForChildren` but says nothing about generic types.

### 7. Players (measured)
Machine as above (Apple M4 Max, macOS 26.4.1, arm64). Each player is a release (non-development) macOS arm64 build of
a scene with a `PlayerHolder` MonoBehaviour and a `PlayerSO` ScriptableObject asset, built in batch mode by
`template/Editor/BuildScript.cs` and run with `-batchmode -nographics`; it writes what it deserialised and runs the
same `JsonProbe` as the Editor. No `link.xml` exists in the project. Command: `./build-player.sh <version> <backend>
<stripping>`; raw: `results/<version>/player-<backend>-<stripping>/` (`player.tsv`, `build-report.txt`,
`player-log-errors.txt`, the scene and asset YAML that was built).

| Unity | Backend | Managed stripping | Build settings | `RuntimeInformation.FrameworkDescription` in the player | Build |
|---|---|---|---|---|---|
| 6000.0.85f2 | IL2CPP | Minimal | IL2CPP Release, OptimizeSpeed, development=false | `Mono Unity IL2CPP (Dec  8 2026 22:38:49)` | Succeeded |
| 6000.0.85f2 | IL2CPP | High | same | same | Succeeded |
| 7000.0.0a23 | IL2CPP | Minimal | same + `-releaseCodeOptimization` | `.NET 10.0.10-dev` | Succeeded |
| 7000.0.0a23 | CoreCLR | Minimal | development=false + `-releaseCodeOptimization` (bundle contains `Data/CoreCLR/native/libcoreclr.dylib` and `Data/Managed/SerProbe.dll`) | `.NET 10.0.10-dev` | Succeeded |

6000.3.30f1 players were not built (time; the 6000.3 Editor results equal 6000.0 on every row).

What the players loaded (scene component and ScriptableObject asset give the same values; `p_go` points to a scene
object in the scene and to a prefab in the asset):

| Field | All four players |
|---|---|
| `Opt<int> p_int` | Some(42) |
| `Opt<string> p_string` | Some("hello") |
| `Opt<GameObject> p_go` | Some(SceneTarget) / Some(PlayerTarget) |
| `Opt<MySerializableStruct> p_struct` | Some(St{a=3,f=1.5}) |
| `Opt<int> p_none` (default) | None(0) |
| `Res<int,string> p_res` | Err("boom") |
| `Opt<int>[] p_array`, `List<Opt<string>> p_list` | [Some(1), None(0)], [Some("a"), None("")] |
| `[SerializeReference] IThing p_sr` = `Box<int>{5}` | Box<Int32>{5} |
| `[SerializeField] Dictionary<int,string> p_dict` | Unity 6: null; Unity 7 IL2CPP and CoreCLR: {1:"one"} |

JSON in players: every `JSON` line of `player.tsv` equals the Editor's line for the same Unity version (`diff` of the
`JSON` lines), except that the 6000.0.85f2 IL2CPP players end the `NullReferenceException` message with a period
(`...instance of an object.`) and the 6000.0 Editor (Mono) does not. In particular, with no `link.xml`:
`FromJson(json, typeof(Opt<>).MakeGenericType(typeof(long)))` and `(typeof(short))` give Some(9), `Box<>` of `double`
gives Box<Double>{2.5}, and `JsonOnlyDto.neverReadByCode` (a field no code reads) is still written and read under High
stripping. The 6000.0 Minimal and High players produce identical `player.tsv` files apart from the header; the 7000
IL2CPP and CoreCLR players produce identical files apart from the header. `player-log-errors.txt` contains only
`Curl error 7` / `Curl error 42` lines (Unity's cloud endpoints, unrelated to serialization) or nothing.

### 8. Cross-version assets (measured)
`./cross-version.sh <from> <to>` copies the `ProbeSO.asset` saved by one Editor into the other version's project (only
the `m_Script` GUID is rewritten; object references keep the other project's GUIDs, so `a_go`/`a_so` become
fake-null as expected), loads it in a fresh `<to>` Editor (`Probe.ReadForeign`), marks it dirty and saves it again.
Raw: `results/<to>/from-<from>/` (`probe-foreign.tsv`, `yaml-input.asset.txt`, `yaml-after-resave.asset.txt`).

YAML written by the two generations differs only in: `m_EditorClassIdentifier: SerProbe::SerProbe.ProbeSO` (Unity 7;
empty in Unity 6), hex-encoded primitive arrays get a suffix (`value: 0100000002000000i` in Unity 7), the
`[SerializeField]` dictionaries and record structs exist only in Unity 7, and `[SerializeReference]` type strings name
`System.Private.CoreLib` instead of `mscorlib` (diff of the two `yaml-ProbeSO.asset.txt`).

| Direction | Result |
|---|---|
| 6000.0.85f2 asset opened in 7000.0.0a23 | every value equal to the 6000.0 reading (diff of `READ-SO` and `FOREIGN`) except object references (other project) and fields that do not exist in the Unity 6 file: `[SerializeField] Dictionary` fields come back as **empty** dictionaries (a fresh `CreateInstance` gives null), record structs default. `[SerializeReference]` generic types written with `mscorlib` load (`Box<int>`, `Box<string>`, `SomeRef<int>`, `HasManagedReferencesWithMissingTypes` = False); the resave rewrites them to `System.Private.CoreLib` and writes `d_dictSF: []` |
| 7000.0.0a23 asset opened in 6000.0.85f2 (run twice, identical) and in 6000.3.30f1 (identical to 6000.0) | `Opt<T>`, `Res<T,E>`, arrays, the `...i` hex arrays and non-generic `[SerializeReference]` classes load. **Every `[SerializeReference]` value whose type string contains `System.Private.CoreLib` is a missing type**: `e_generic` (`Box<int>`), `e_optSome` (`SomeRef<int>`), the `Box<string>` inside `e_list`, and the boxed `Int32` come back null; `HasManagedReferencesWithMissingTypes` = True and the console prints `Missing types referenced from component ProbeSO on game object ProbeSO`. After the resave their data is still in the file (missing-type data is preserved), but the **dictionary data is gone**: `d_dictSF` / `d_dictOptSF` are removed from the YAML |

## Answers to the follow-up questions

### Must a Unity-serializable optional be a non-`readonly` struct with non-`readonly` fields?
Yes, on all three versions (measured, table 1): `readonly` fields are never written or read by the asset serializer,
`JsonUtility` or `EditorJsonUtility`, whether they are plain `readonly` fields, fields of a `readonly struct`, or the
compiler-generated backing fields of `{ get; init; }` and `{ get; }` auto-properties (including positional records and
positional record structs). There is no console or compiler warning in any version (measured: `editor-log-excerpt.txt`
contains only CS0414 "assigned but never used" for the probe's own private fields). `[SerializeField]` on a `readonly`
field is accepted silently and does nothing.

What it costs (inference unless marked):
- The type cannot be declared `readonly struct`, so the compiler cannot assume immutability: calling a member that is
  not marked `readonly` on an `in` parameter or a `readonly` field makes a defensive copy. Marking each member
  `readonly` (C# 8 readonly members, available in Unity 6's C# 9) removes those copies without making the struct a
  `readonly struct` (cited: C# reference, "readonly instance members",
  https://learn.microsoft.com/dotnet/csharp/language-reference/builtin-types/struct#readonly-instance-members,
  accessed 2026-12-08).
- The public surface can still be immutable: private `[SerializeField]` fields, a constructor/factory, get-only
  properties and no setters (that is exactly `Opt<T>` here, and it round-trips; measured). Mutation remains possible
  through `SerializedProperty`, `JsonUtility.FromJsonOverwrite` on a boxed copy (measured: `FromJsonOverwrite boxed
  Opt<int> {value:9}` gives Some(9)), reflection, and `this = ...` inside the type's own methods.
- The serializer normalises hidden values (measured): None of a class `T` comes back holding a default instance, None
  of an array comes back as `[]`, Some(null string) comes back as Some(""), Some(null object) as an Editor fake-null.
  An equality/hash implementation must ignore `value` when `hasValue` is false, and `Some(null)` cannot be preserved.
- Prefab overrides and multi-object edits address `hasValue` and `value` separately (measured, section 5), so an
  instance can combine the prefab's `value` with its own `hasValue`; a custom drawer should edit both together.

### Can the same struct be engine-free and Inspector-serializable?
| Option | Compiles without UnityEngine | Serialized by Unity | Verified |
|---|---|---|---|
| `[System.Serializable]` + **public** fields (`EfOpt<T>` in a `noEngineReferences` assembly) | yes | yes | measured (`verify-engine-free.sh` exit 0; table 1) |
| private fields with `#if UNITY_5_3_OR_NEWER [UnityEngine.SerializeField] #endif` (`CondOpt<T>`) | yes (plain .NET SDK 9.0.202, no `UNITY_*` symbol) | yes, when Unity compiles the source | measured |
| a look-alike `UnityEngine.SerializeField` attribute declared in the engine-free assembly (`EfCondOpt<T>`) | yes | **no** | measured |
| `[field: SerializeField]` auto-properties | only with the same `#if` | yes (`{get; private set;}` only) | measured |
| a precompiled engine-free DLL with private fields | yes | no (inference from the polyfill row: Unity does not see the attribute) | not measured |
| `[assembly: MakeSerializable(typeof(T))]` (UnityEngine, present in 6000.3 and 7000.0, not 6000.0) | the target type yes (the attribute sits in a Unity-side assembly) | not for a plain field (measured: still null after reload). Under `[SerializeReference]` the class is serialized with or without it; the attribute only removes the "missing the [Serializable] attribute" warning (measured, 6000.3.30f1 and 7000.0.0a23). The constructor rejects value types and interfaces, so it cannot help a struct | measured (section 2) + cited (Scripting API 7000.0; UnityCsReference tag 7000.0.0a23 `Runtime/Export/Serialization/Serialization.cs` lines 16-37) |

### Unity 7 (7000.0.0a23) differences
- `[SerializeField] Dictionary<K,V>` is serialized (YAML sequence of `key`/`value`; `SerializedProperty` array of
  `SerializedKeyValue`2`; built-in `DictionaryDrawer`), including `Dictionary<string, Opt<int>>`. A `public` dictionary
  without the attribute is still not serialized (measured). Unity documents this as opt-in from 6.6 (cited:
  https://docs.unity.com/en-us/engine/6000.6/manual/programming-environment/code-reload-serialization/script-serialization/dictionaries,
  accessed 2026-12-08). 6000.0 and 6000.3 serialize neither form (measured).
- The project compiles with `LangVersion latest` / `net10.0` (measured, Environment), so `record struct` exists; it
  follows the ordinary field rules (measured, table 1).
- Players: the `[SerializeField] Dictionary<int,string>` loads in both the IL2CPP and the CoreCLR player (measured,
  section 7); everything else in the player table is identical to Unity 6.
- Assets: Unity 6 assets open in Unity 7 without loss; Unity 7 assets opened in Unity 6.0/6.3 lose every
  `[SerializeReference]` value of a generic or primitive type (missing type, data kept in the file) and drop the
  dictionary data on save (measured, section 8).
- `[SerializeReference]` warnings: a class without `[Serializable]` is still serialized; 6000.3 and 7000 warn
  (`MakeSerializable` removes the warning), and 7000 additionally warns when an abstract base class lacks
  `[Serializable]` (measured, section 2).
- `readonly`, `init` and get-only backing fields: unchanged, not serialized (measured).
- Auto-property backing fields: unchanged, `[field: SerializeField]` with `{get; private set;}` gives the YAML key
  `<Value>k__BackingField` (measured).
- `[SerializeReference]` type strings of generic types name `System.Private.CoreLib` instead of `mscorlib` (measured,
  YAML and JSON); loading a Unity 6 asset in Unity 7: see section 8.
- `JsonUtility` writes 64-bit `instanceID` values (measured).
- New attributes in `UnityEngine.CoreModule.dll` compared with 6000.0.85f2: `DictionaryDisplayAttribute`,
  `DictionaryDisplayForTypeAttribute`, `MakeSerializableAttribute` (measured with `strings` on the installed DLLs;
  `MakeSerializableAttribute` is also present in 6000.3.30f1). No new attribute for structs or readonly fields was found.
- Drawer resolution code is unchanged between 6000.0.85f2 and 7000.0.0a23 for the generic lookup (cited, section 6),
  but the order of two drawers registered for the same open type differs (measured).

## Findings
Each item says how it is known. "All versions" means 6000.0.85f2, 6000.3.30f1 and 7000.0.0a23 Editors.

1. Measured (all versions; SO and prefab; same process and a second Editor process): a `[Serializable] struct Opt<T>`
   with `[SerializeField] private bool hasValue; [SerializeField] private T value;` round-trips for every `T` tried:
   int, float, string, Vector3, enum, GameObject, ScriptableObject, `[Serializable]` class and struct, `Opt<Opt<int>>`,
   arrays and lists in both directions, AnimationCurve, inside classes and structs, 11 levels deep. The same holds in
   IL2CPP players (6000.0 Minimal and High stripping, 7000 Minimal) and the 7000 CoreCLR player, with no `link.xml`.
2. Measured (all versions): the serializer rewrites the hidden half. None of a class `T` reloads holding a default
   instance, None of an array reloads as `[]`, Some(null string) reloads as Some(""), Some(null object) as a fake-null.
   `JsonUtility.FromJson` gives Some(null) for `{"hasValue":true}` on string/array `T`. Inference: equality and hashing
   must ignore `value` when `hasValue` is false, and Some(null) cannot survive an asset round trip.
3. Measured (all versions, asset serializer and JsonUtility): `readonly struct`, `readonly` fields, `{ get; init; }`,
   `{ get; }` and positional records are silently not serialized (no warning; `[SerializeField]` on a readonly field
   is ignored). A serializable optional must keep non-`readonly` fields; immutability can only be in the public API.
   `[field: SerializeField] T P { get; private set; }` works but stores `<P>k__BackingField`.
4. Measured: an engine-free assembly (`noEngineReferences`) can hold a serializable optional only with **public**
   fields, or with private fields behind `#if UNITY_5_3_OR_NEWER [UnityEngine.SerializeField] #endif` when Unity
   compiles the source. A look-alike `UnityEngine.SerializeField` attribute declared in that assembly is ignored.
   `MakeSerializable` (6000.3+) cannot help: classes only, and only under `[SerializeReference]` (cited + measured).
5. Measured (all versions, IMGUI `OnGUI` and UI Toolkit `CreatePropertyGUI` both executed): one
   `[CustomPropertyDrawer(typeof(Opt<>))]` with no closed registrations draws every `Opt<T>` field, nested `Opt`,
   array and list elements, and `Opt` inside classes and structs. A drawer registered for one closed type
   (`OptClosed<int>`) is used for that type only (`OptClosed<string>` gets the default foldout); a user drawer for a
   closed type overrides a package drawer for the open type; a subclass of a generic type
   (`IntGBoxNC : GBoxNC<int>`) needs `useForChildren: true`. When a package and the user both register the same
   open type, 6000.0/6000.3 used the package's and 7000.0.0a23 the user's. Cited (UnityCsReference
   `ScriptAttributeUtility.cs`): exact type first, then the generic definition; the first registered drawer of a key
   wins, in `TypeCache` order. Inference: that order is not a contract, so a second open-type drawer is not a reliable
   override mechanism.
6. Measured (all versions): prefab overrides and multi-object edits address `hasValue` and `value` separately; an
   instance can end up None("changed-in-prefab") and a two-object edit of `.value` gives Some(7) / None(7).
7. Measured (all versions): `JsonUtility` never reports a missing or ill-typed member (`{"hasValue":true}` → Some(0),
   `{"value":7}` → None(7), wrong types or casing → None(0)); `""`/null throw `NullReferenceException`, non-objects
   `ArgumentException`. `Nullable<T>`, `Dictionary`, `List` and arrays at top level serialize to `{}`.
8. Measured (all versions): `int?`, `Nullable<struct>`, ValueTuple fields, `KeyValuePair` and dictionaries without
   `[SerializeField]` are not serialized and produce no warning. `[SerializeField] Dictionary<K,V>` is serialized
   only in 7000.0.0a23 (Editor, IL2CPP and CoreCLR players), including `Dictionary<string, Opt<int>>`.
9. Measured: `[SerializeReference]` is the only built-in "absent = null" encoding (`rid: -2`). It handles generic
   classes and shared references; it loses a boxed `int` (reloads 0) yet keeps a boxed struct and a class without
   `[Serializable]`, both of which the Scripting API says are not supported (cited). Unknown types become null with the
   data kept in the file (all versions).
10. Measured: Unity 7 assets are not backward compatible for `[SerializeReference]` generics: their type strings name
    `System.Private.CoreLib`, which 6000.0 and 6000.3 treat as missing types; a Unity 6 save then drops Unity 7
    dictionary data. Unity 6 assets open in Unity 7 without loss and are rewritten on save.
11. Measured (all versions): a field missing from an existing asset or prefab (a newly added field) takes its C#
    initializer (`= new Opt<int>(5)` → Some(5)); without an initializer it is `default` (None).

### What failed, surprised, or is not verified
- Failure, fixed: `EditorGUI.PropertyField` outside `OnGUI` throws `ArgumentException: You can only call GUI functions
  from inside OnGUI.` even inside the internal `GUIUtility.BeginGUI`; replaced by a real `EditorWindow.OnGUI`.
- Failure, worked around: Unity 7000.0.0a23 sometimes leaves an empty `Library/MSBuild/ProjectCache/Debug.unity.restore.cache`
  when the Editor exits; the next start fails with `System.Text.Json.JsonException: The input does not contain any
  JSON tokens` and `Scripts have compiler errors.` `run-editor.sh` and `cross-version.sh` delete an empty copy in their
  own generated project before starting Unity (seen once in four 7000 runs).
- Failure, rerun: one 6000.3.30f1 run hit `IOException: Disk full` (other agents' builds filled the disk); the whole
  run was repeated and the results here come from the clean rerun.
- Surprise, rerun to confirm: Unity 7 assets losing `[SerializeReference]` generics in Unity 6 (two runs on 6000.0 plus
  one on 6000.3, identical); `[SerializeReference]` serializing a class without `[Serializable]` (6000.3 twice, 6000.0
  and 7000 once each, identical).
- Not verified: 6000.3.30f1 players; Mono-backend players; mobile/WebGL players; a precompiled engine-free DLL with
  private fields; the Inspector's visual result (no screenshots, only drawer calls); Undo/redo and domain-reload
  behaviour of `Opt<T>` values; nesting deeper than 11 levels; whether a property drawer runs for dictionary values in
  Unity 7 (`DictionaryView` was created, but no `OptDrawer` call for `Dictionary<string, Opt<int>>` values was seen
  within 60 frames). Timings are not reported (shared machine).
