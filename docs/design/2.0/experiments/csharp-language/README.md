# C# language and runtime features a Unity package can use (6000.0.85f2, 6000.3.30f1, 7000.0.0a23)

Research A (#121). Status: finished 2026-12-09 with the data collected on 2026-12-08; three player targets could not
be measured (see [Not verified](#not-verified)). Raw outputs are in `results/`; the merged matrix is
[`results/summary.md`](results/summary.md).

Labels: **[measured]** = produced by a command in this directory, raw output file named; **[cited]** = Unity manual
(URL, accessed 2026-12-08) or a file shipped with the Editor (path + line); **[inference]** = my conclusion, not run.

## Answer

| | 6000.0.85f2 and 6000.3.30f1 | 7000.0.0a23 |
|---|---|---|
| Compiler | Roslyn 4.3.1 (`csc -version` 4.3.1-3.22526.13), run on the Editor's .NET 6.0.21 host [measured, `results/compilers.txt`] | Roslyn 5.6.0 (5.6.0-2.26377.103) from the bundled .NET SDK 10.0.303, through MSBuild [measured, same file] |
| Default `-langversion` | `-langversion:9.0` in Unity's response file [measured, `results/base-rsp-6000.0.85f2.txt` line 376] | `/langversion:latest` = **C# 14** [measured, `results/u7-editor-csc-args.txt`] |
| Highest a package can ask for | `preview` (accepted values: up to `10.0`, `latest`, `preview`; Roslyn 4.3's `preview` = C# 10 + part of C# 11) [measured] | `preview` (C# 14 + C# 15 preview features in Roslyn 5.6) [measured] |
| How a package raises it | `csc.rsp` next to the package's `.asmdef` [measured, embedded package] | the same `csc.rsp`; Unity 7 turns it into `<CompilerResponseFile>` and passes it after `/langversion:latest`, so it wins [measured, `results/u7-cscrsp-test.txt`, `results/u7-msbuild-evidence.txt`] |
| Class library scripts compile against | .NET Standard 2.1 (`netstandard 2.1.0.0`) [measured, `results/editor-6000.0.85f2.tsv`] | .NET 10 (`System.Runtime 10.0.0.0`, `TargetFramework net10.0`) [measured, `results/editor-7000.0.0a23.tsv`] |
| Editor runtime | Mono 6.13.0, `Environment.Version` 4.0.30319.42000 [measured] | .NET 10.0.10-dev (CoreCLR) [measured] |
| Players | IL2CPP: "Mono Unity IL2CPP", corlib `mscorlib 4.0` [measured, `results/player-6000.0.85f2-il2cpp.tsv`]; Mono player: not measured | CoreCLR: .NET 10.0.10-dev [measured, `results/player-7000.0.0a23-coreclr.tsv`]; IL2CPP: the build compiled the probes against `System.Runtime` (net10) and its stripped inputs include `System.Private.CoreLib` [measured, `results/u7-msbuild-evidence.txt`]; run not measured |

What a package can use, in one sentence per case:

- **Unity 6000.0 / 6000.3, no `csc.rsp`:** C# 9 minus covariant returns, plus records / `init` / `[ModuleInitializer]` /
  `[SkipLocalsInit]` / `[CallerArgumentExpression]` once the package declares the attribute types itself (internal);
  .NET Standard 2.1 APIs only. 21 of 88 probes compile at C# 9 (four of them only because Roslyn 4.3 ignores a
  polyfilled attribute: interceptors, `[OverloadResolutionPriority]`, `[Experimental]`); apart from the two ignored
  attributes, every one of them that was run passed in the Editor and the IL2CPP player.
  [measured, `results/csc-6000.0.85f2.tsv`, `results/summary.md`]
- **Unity 6000.0 / 6000.3, package `csc.rsp` with `-langversion:preview`:** additionally all of C# 10 except
  `[AsyncMethodBuilder]` on methods, and the C# 11 subset Roslyn 4.3 has: raw strings, list patterns, `required`
  (with polyfill), `scoped`, `ref` fields, UTF-8 literals, generic attributes, `>>>` / checked operators,
  auto-default structs. 37 of 88 compile; 33 of 35 run correctly in the Mono Editor; 32 of 34 in the IL2CPP player.
  **Generic attributes crash the IL2CPP build** on 6000.0 (and, by the same error, 6000.3). The two run failures are
  silent: interceptors and `[OverloadResolutionPriority]` compile (polyfilled attribute) but Roslyn 4.3 ignores them.
  Not available at any setting: file-local types, static abstract interface members / generic math, numeric `IntPtr`,
  covariant returns, everything from C# 12 on, and every .NET 5+ API probed. [measured]
- **Unity 7000.0.0a23, no `csc.rsp`:** C# 14 on .NET 10. 83 of 88 probes compile; all 85 probes of the run (the 83 plus
  the two preview features below, built with the package's `-langversion:preview` `csc.rsp`) run correctly in the Editor
  and in the CoreCLR player, including extension members, `field`, `params`
  spans, `allows ref struct`, static abstract members, generic math, `[OverloadResolutionPriority]`, `TimeProvider`.
  Interceptors compile by default only in namespace `Unity.Burst.Interceptors`. [measured]
- **Unity 7000.0.0a23, `csc.rsp` with `-langversion:preview`:** adds C# 15 union types (with an `IUnion` /
  `[Union]` polyfill) and collection expression arguments (`[with(capacity: 32), ...]`); dictionary expressions do not
  exist in Roslyn 5.6. [measured]
- **Unity 7000.0.0a23 IL2CPP:** a lambda with a default parameter value (C# 12) crashes the IL2CPP build. Nothing else
  could be measured on this target (see Failures). [measured: the crash; inference: which source construct causes it]
- **Caveat for Unity 7:** the C# version is not fixed per Unity version. The Unity SDK says "the framework and C# version
  follow the API compatibility level", and falls back to `netstandard2.1` / `LangVersion 9.0` [cited, Unity.Sdk
  1.0.138 `Sdk/Sdk.targets` lines 3-12, `Sdk/Sdk.props` lines 55-57, copied in `results/u7-msbuild-evidence.txt`]. A
  fresh 7000.0.0a23 project defaults to API level `NET` (value 7) and so to net10.0 / `latest` [measured,
  `results/env-7000.0.0a23.txt`]. A Unity 7 project switched to .NET Standard 2.1 would compile packages as C# 9 on
  netstandard2.1 [inference, not run]. A package that must work in every Unity 7 project therefore cannot rely on the
  C# 14 default; it can pin its own version with `csc.rsp` (but not the class library) [inference].

## Practical floor for one source tree that targets 6000.0 and 7000.0 [inference from the measurements above]

1. Shared code: C# 9 syntax with internal polyfills (`_Polyfills.cs` pattern) and the .NET Standard 2.1 API surface.
   That compiles on 6000.x by default and on 7000.0 at any API level.
2. A package `csc.rsp` can lift the shared assembly. `-langversion:preview` on Roslyn 4.3 gives C# 10 + the C# 11
   subset above (measured), but the same file then turns on C# 15 preview on Unity 7 (measured: unions compile), and
   generic attributes must still be avoided because of IL2CPP. `-langversion:latest` would give C# 10 on Unity 6 and C# 14
   on Unity 7 (Roslyn semantics of `latest`; the value is accepted by both compilers [measured, `compilers.txt`], but
   this setting was not run through the matrix). Either way the shared code must stay within what Roslyn 4.3 accepts.
3. Unity 7-only code (extension members, static abstract members, `params ReadOnlySpan<T>`, `allows ref struct`,
   `[OverloadResolutionPriority]`, .NET 10 APIs) goes into a separate assembly gated by the asmdef, or behind
   `#if UNITY_7000_0_OR_NEWER`. All three gates were verified with C# 14 source [measured, `results/editor-*.tsv`,
   `results/player-*.tsv`, gate rows]:
   - asmdef `defineConstraints: ["UNITY_7000_0_OR_NEWER"]`: assembly absent on 6000.0 / 6000.3 (no compile error),
     compiled and ran on 7000.0 (Editor and CoreCLR player).
   - asmdef `versionDefines` (`"name": "Unity", "expression": "7000.0.0a1"`) + `defineConstraints` on that define: same.
   - `#if UNITY_7000_0_OR_NEWER` around C# 14 code in an assembly without `csc.rsp`: Roslyn 4.3 skips the disabled text
     (6000.0 Editor + IL2CPP player and 6000.3 Editor took the pre-7 branch without errors), 7000.0 ran the C# 14 branch.
4. Avoid in shared code even where it compiles: generic attributes (IL2CPP crash on 6000.x), lambda default parameter
   values (IL2CPP crash on 7000.0), `ref` fields on 6000.x (Roslyn 4.3 emits real `int32&` fields although
   `RuntimeFeature.ByRefFields` is false on Mono and IL2CPP; they ran correctly in the probe, but this relies on the old
   compiler not checking the runtime flag [measured, `results/il-evidence-6000.0.txt`]), `[Experimental]` (Roslyn 4.3
   ignores it: `x12_experimental_unsuppressed` compiles on 6000.x and is an error on 7000.0 [measured]), interceptors
   and `[OverloadResolutionPriority]` (silently ignored on 6000.x [measured]).

## Results

### Compile matrix (88 probe files, compiled alone with Unity's own compiler, references and options)

Source: `results/csc-<version>.tsv` (columns: default, `preview`, `preview` without `_Polyfills.cs`, first errors).
6000.0.85f2 and 6000.3.30f1 give identical results [measured: `diff` of the first seven columns is empty].

| | 6000.0 / 6000.3 | 7000.0.0a23 |
|---|---|---|
| compiles at Unity's default (9.0 / latest) | 21 | 83 |
| compiles at `preview` | 37 (16 only with `preview`) | 85 (2 only with `preview`: unions, collection expression arguments) |
| needs an internal polyfill to compile | 12 (`IsExternalInit`, `ModuleInitializer`, `SkipLocalsInit`, `CallerArgumentExpression`, interpolated string handler attributes, `RequiredMember`/`CompilerFeatureRequired`/`SetsRequiredMembers`, `Experimental`, `OverloadResolutionPriority`, nullable attributes) | 0 (all exist in .NET 10; the polyfills are `#if`-ed out) |
| never compiles | 51 | 3 (dictionary expressions: `CS1003`; `x12` expected error; interceptor outside an allowed namespace: `CS9137`, compiles with `-features:InterceptorsNamespaces=...`) |

Exact errors that decide the design on 6000.x at `preview` [measured, `results/csc-6000.0.85f2.tsv`, column `raised_error`]:

| feature | error |
|---|---|
| covariant returns | `CS8830: Target runtime doesn't support covariant return types in overrides` |
| static abstract members | `CS8919: Target runtime doesn't support static abstract members in interfaces.` |
| generic math | `CS0246: The type or namespace name 'INumber<>' could not be found` |
| file-local types | `CS1585: Member modifier 'static' must precede the member type and name` (no `file` keyword in 4.3) |
| `[AsyncMethodBuilder]` on a method | `CS0592: Attribute 'AsyncMethodBuilder' is not valid on this declaration type` (netstandard 2.1's attribute usage) |
| collection expressions (all forms) | `CS1525: Invalid expression term '['` |
| primary constructors | `CS1514: { expected` |
| `params ReadOnlySpan<T>` / collections | `CS0225: The params parameter must be a single dimensional array` |
| extension blocks (C# 14) | `CS0106: The modifier 'public' is not valid for this item` |
| `field` keyword | `CS0103: The name 'field' does not exist in the current context` |
| `[UnscopedRef]` (polyfilled) | `CS8170: Struct members cannot return 'this' or other instance members by reference` |
| `UnmanagedCallersOnly` | `CS0122: 'UnmanagedCallersOnlyAttribute' is inaccessible due to its protection level` |
| .NET 5+ APIs (`ArgumentNullException.ThrowIfNull`, `Random.Shared`, `TimeProvider`, `Unsafe`, `Channels`, `StackTraceHidden`, `CancellationTokenSource.TryReset`, ...) | `CS0117` / `CS0103` / `CS0246` (not in .NET Standard 2.1) |

### Run matrix

`results/summary.md` has one row per feature; `results/features-<version>.tsv` has the values and errors. Each run's
header records `Application.unityVersion`, `FrameworkDescription`, backend define, corlib, referenced assemblies and
`RuntimeFeature.IsSupported(...)`.

| target | runtime (measured) | probes run | correct | not correct | raw file |
|---|---|---|---|---|---|
| 6000.0.85f2 Editor | Mono 6.13.0, refs netstandard 2.1, `NET_STANDARD_2_1` | 35 | 33 | interceptor not applied; `[OverloadResolutionPriority]` ignored | `results/editor-6000.0.85f2.tsv` |
| 6000.3.30f1 Editor | identical to 6000.0 | 35 | 33 | same 2 | `results/editor-6000.3.30f1.tsv` |
| 6000.0.85f2 IL2CPP player | Mono Unity IL2CPP, corlib mscorlib 4.0, dynamic code not supported | 34 (generic attributes excluded) | 32 | same 2 | `results/player-6000.0.85f2-il2cpp.tsv` |
| 7000.0.0a23 Editor | .NET 10.0.10-dev, refs System.Runtime 10.0, all 8 `RuntimeFeature` flags true | 85 | 85 | - | `results/editor-7000.0.0a23.tsv` |
| 7000.0.0a23 CoreCLR player | .NET 10.0.10-dev, same | 85 | 85 | - | `results/player-7000.0.0a23-coreclr.tsv` |
| 6000.0.85f2 Mono player | - | not measured: build failed (infrastructure, see Failures) | | | `results/build-errors-6000.0.85f2-mono.txt` |
| 6000.3.30f1 IL2CPP player | - | not measured: IL2CPP crash (generic attributes) | | | `results/build-errors-6000.3.30f1-il2cpp.txt` |
| 6000.3.30f1 Mono player | - | not run (optional target) | | | |
| 7000.0.0a23 IL2CPP player | - | not measured: IL2CPP crash (lambda default parameter) | | | `results/build-errors-7000.0.0a23-il2cpp.txt` |

`RuntimeFeature` on 6000.x (Editor and IL2CPP): `DefaultImplementationsOfInterfaces` true; `CovariantReturnsOfClasses`,
`VirtualStaticsInInterfaces`, `ByRefFields`, `NumericIntPtr`, `ByRefLikeGenerics`, `UnmanagedSignatureCallingConvention`
false [measured]. Default interface methods ran correctly on Mono and IL2CPP [measured].

IL checks on 6000.0 (`monodis` of the Editor-compiled assembly) [measured, `results/il-evidence-6000.0.txt`]:
`[ModuleInitializer]` produces a module `.cctor` that calls the method; `[SkipLocalsInit]` produces `.locals` without
`init`; `ref` fields are emitted as `int32&` fields. So the manual's "unsupported" C# 9 features are not rejected by
Unity 6's compiler once the attribute types exist.

### Compiler arguments Unity passes

- 6000.x [measured, `results/base-rsp-6000.0.85f2.txt`, `results/base-rsp-6000.3.30f1.txt`]: `-langversion:9.0`,
  `/nowarn:0169 0649 0282 1701 1702`, no `-nullable`, no `-warnaserror`, netstandard 2.1 reference set.
- 7000.0 Editor (`Debug`) [measured, `results/u7-editor-csc-args.txt`]: `/langversion:latest`, `/warn:4`,
  `/warnaserror-` (only `NU1605`, `SYSLIB0011` as errors), `/nowarn:MSB3277,CS0169,CS0649,CS0282,1701,1702,8002`,
  `/features:"InterceptorsNamespaces=;Unity.Burst.Interceptors;;Microsoft.Extensions.Validation.Generated"`,
  `/unsafe+`, Unity analyzers and source generators. MSBuild properties: `Nullable` empty, `TreatWarningsAsErrors`
  false, `EnableNETAnalyzers` false, `ImportDirectoryBuildProps` false.
- 7000.0 player (`StandaloneOSX+Release`) [measured, `results/u7-msbuild-evidence.txt`]: the same with `/optimize+`,
  `/debug-`, and `@Library/MSBuild/ResponseFiles/LangProbe.Features.rsp` after `/langversion:latest`.

### `csc.rsp` and other ways to set the language version

- 6000.x: a `csc.rsp` with `-langversion:preview` next to the asmdef of an embedded package
  (`Packages/com.langprobe.features/Runtime/csc.rsp`) raised that assembly only; all run results above come from that
  setup [measured]. Without it, the same syntax fails: `NoRsp.cs(3,1): error CS8773: Feature 'file-scoped namespace' is
  not available in C# 9.0. Please use language version 10.0 or greater.` [measured, `results/negative-6000.0.85f2.txt`].
  A per-assembly `csc.rsp` with `-nullable:enable -warnaserror+` turned `string s = null;` into
  `error CS8600` / `error CS8603` [measured, same file].
- 7000.0: `csc.rsp` still works, for an `Assets/` asmdef and for an embedded package asmdef: Unity writes
  `<CompilerResponseFile>$(SolutionDir)Library/MSBuild/ResponseFiles/<assembly>.rsp</CompilerResponseFile>` into the
  generated `<assembly>.gen.csproj`; both assemblies compiled C# 15 preview syntax and saw their `-define:` [measured,
  `results/u7-cscrsp-test.txt`].
- 7000.0 `Directory.Build.props`: "disabled by default", needs `ProjectSettings/enableDirectoryBuild.config`, and
  "Even when enabled, `Directory.Build.*` is never applied to package projects" [cited,
  https://docs.unity.com/en-us/engine/7000.0/manual/programming-environment/script-compilation/msbuild/unity;
  same rule in `Sdk.props` lines 117-126]. `UnityProject.Build.props` is the project-wide alternative [cited, same page]
  and, being a project file, is not a package mechanism [inference]. So for a package, `csc.rsp` is the only per-assembly
  language-version switch found.
- Packages installed from a registry or git (read-only `Library/PackageCache`) were not tested; only embedded packages
  [not verified].

### Polyfill conflicts (`IsExternalInit`, two package assemblies, one consumer) [measured, `results/polyfill-conflict-*.txt`]

| case | 6000.0 (Roslyn 4.3, C# 9, netstandard 2.1) | 7000.0 (Roslyn 5.6, net10) |
|---|---|---|
| two packages with a **public** polyfill, consumer has none | `error CS0518: Predefined type 'System.Runtime.CompilerServices.IsExternalInit' is not defined or imported` | compiles |
| same, consumer declares its own internal one | compiles | compiles |
| one package with a public polyfill, consumer has none | compiles (silent dependency on that package) | compiles |
| two packages with **internal** polyfills, consumer has none | `CS0518` (internal types are not visible) | compiles |
| same, consumer declares its own internal one | compiles | compiles |

Conclusion [inference]: every assembly declares its own **internal** polyfills, guarded by `#if !NET5_0_OR_GREATER`
etc.; never ship them public. An internal polyfill works in the Editor and the IL2CPP player [measured: init-only,
records, module initializer, required members ran in both].

### Nullable reference types and warnings

- Nullable is off by default on all three versions (no `-nullable` on 6000.x; `Nullable` empty on 7000.0) [measured].
- `#nullable enable` per file works on all three; a package can also enable it per assembly with `csc.rsp`
  `-nullable:enable` [measured on 6000.0, `results/negative-6000.0.85f2.txt`].
- UnityEngine is not annotated: `GetComponent<T>`, `GameObject.Find`, `TryGetComponent`, `FindFirstObjectByType` carry
  no nullable attributes; 0 of 1197 (6000.0) and 1 of 1217 (7000.0) `UnityEngine.CoreModule` exported types carry
  `Nullable`/`NullableContext` [measured, `results/env-*.txt`]. Dereferencing `GameObject.Find(...)` in a
  `#nullable enable` file gives no warning; only the control line (`string?` dereference) warns:
  `NullableProbe.cs(15,43): warning CS8602` [measured, `results/compile-6000.0.85f2.txt`, `results/compile-7000.0.0a23.txt`].
- Unity 7 does not treat warnings as errors by default (`TreatWarningsAsErrors` false, `/warnaserror-`), keeps warning
  level 4 and turns the .NET SDK analyzers off [measured]. The SDK comment says why: for net5+ the .NET SDK would raise
  the warning level and enable CA analyzers, "which a project's -warnaserror+ (csc.rsp) turns into errors in package
  code" [cited, `Sdk.props` lines 101-107]. Unity 7 adds its own analyzer warnings, e.g.
  `warning UAC0009: The DEVELOPMENT_BUILD scripting symbol has been removed and is no longer defined` [measured,
  `results/compile-7000.0.0a23.txt`].

### Interceptors

- 6000.x: Roslyn 4.3 has no interceptors; a declared `InterceptsLocationAttribute` compiles and is ignored; the call is
  not intercepted (Editor and IL2CPP) [measured].
- 7000.0: interceptors work by default only if the interceptor is in a namespace listed in `InterceptorsNamespaces`;
  Unity lists `Unity.Burst.Interceptors` [measured: probe in that namespace ran in Editor and CoreCLR player;
  cited, `Sdk.props` line 163]. Any other namespace gives `CS9137: The 'interceptors' feature is not enabled in this
  namespace` and compiles with `-features:InterceptorsNamespaces=...` [measured with csc directly]. Whether a
  `csc.rsp` `-features:` line adds to Unity's list or replaces it was not tested [not verified]. Using Burst's namespace
  is borrowing another product's opt-in [inference]. The probe used the file-path form of `[InterceptsLocation]`;
  a source generator (the normal route) was not built [not verified].

### What the manual says [cited, accessed 2026-12-08]

- C# compiler page, identical on all three versions
  (https://docs.unity.com/en-us/engine/6000.0/manual/programming-environment/overview-of-dot-net-in-unity/csharp-compiler,
  .../6000.3/..., .../7000.0/...): "**C# compiler**: Roslyn", "**C# language version**: C# 9.0". Unsupported under
  C# 9.0: "Suppress emitting localsinit flag", "Covariant return types", "Module Initializers", "Extensible calling
  conventions for unmanaged function pointers", "Init only setters". "If you try to use unsupported features in your
  project, compilation generates errors." "Users can work around this issue by declaring the
  `System.Runtime.CompilerServices.IsExternalInit` type in their own projects." "You shouldn't use C# records in
  serialized types because Unity's serialization system doesn't support C# records." The page says nothing about
  `csc.rsp`; it points to "Conditional compilation in Unity".
- .NET profile support, 6000.0
  (https://docs.unity.com/en-us/engine/6000.0/manual/programming-environment/overview-of-dot-net-in-unity/dotnet-profile-support):
  ".NET Standard 2.1 ... This is the default API compatibility Level." and ".NET Framework: .NET Framework 4.8 ...".
- .NET profile support, 7000.0 (same path under 7000.0): .NET Standard 2.1 is "the default API compatibility Level";
  "The CoreCLR scripting back end only supports .NET Standard."; an iOS-only experimental ".NET Standard 2.1 - .NET
  Preview" level "Compiles against the .NET Standard 2.1 API surface and C# language version 9.0".
- MSBuild compilation in Unity, 7000.0
  (https://docs.unity.com/en-us/engine/7000.0/manual/programming-environment/script-compilation/msbuild/unity):
  "Unity scripting backends only support `netstandard2.1` (or opt-in `net10.0` via `enablelastdotnet.config`)."

**Manual vs measurement.** (1) All three manuals say C# 9.0; 7000.0.0a23 compiles with `latest` = C# 14 by default
[measured]. (2) The 7000.0 manual says .NET Standard 2.1 is the default and CoreCLR only supports .NET Standard; the
fresh 7000.0.0a23 project uses API level `NET`, net10.0, and the CoreCLR player runs against `System.Runtime 10.0`
without any `enablelastdotnet.config` [measured, `results/env-7000.0.0a23.txt`, `results/u7-msbuild-evidence.txt`].
The alpha manual lags the alpha Editor [inference]. (3) On 6000.x, module initializers, init-only setters and
`SkipLocalsInit` compile and run once the attribute types exist; only covariant returns produce the promised error
[measured].

## Failures

- **IL2CPP, 6000.0.85f2, generic attributes.** Full probe set: `System.InvalidCastException: Unable to cast object of type
  'Unity.IL2CPP.DataModel.MethodRefOnTypeInst' to type 'Unity.IL2CPP.DataModel.MethodDefinition'.` in
  `DefinitionPopulater.PopulateCustomAttrProvider` [measured, `results/build-errors-6000.0.85f2-il2cpp.txt`]. The same
  set without `c11_generic_attributes` built and ran [measured]. A confirming build with only that probe failed for an
  unrelated reason (below), so the attribution rests on the one exclusion [measured, partial].
- **IL2CPP, 6000.3.30f1:** the same exception with the full set [measured, `results/build-errors-6000.3.30f1-il2cpp.txt`];
  generic attributes as the cause is an inference from the identical stack.
- **IL2CPP, 7000.0.0a23:** `Error: IL2CPP error for method 'TResult <>f__AnonymousDelegate0`2::Invoke(T1)' in assembly
  '.../ManagedStripped/arm64/LangProbe.Features.dll'` / `System.ArgumentOutOfRangeException: Cannot create a constant
  value for types of T1 for arg (Parameter 'declaredParameterOrFieldType')` in `MetadataUtils.GetBytesForConstantValue`
  [measured, `results/build-errors-7000.0.0a23-il2cpp.txt`]. The synthesized anonymous delegate with a default parameter
  value comes from `var f = (int x = 5) => x + 1;` in `c12_default_lambda_parameters` [inference from the error; the
  rebuild without it was not run].
- **6000.0.85f2 Mono player and the generic-attribute-only IL2CPP build:** `bee_backend: error: Unable to rename state
  file 'Library/Bee/TundraBuildState.state' => 'Library/Bee/TundraBuildState.state.map'` while the disk was full
  (session killed shortly after) [measured, `results/build-errors-6000.0.85f2-mono.txt`,
  `results/build-errors-6000.0.85f2-il2cpp-genattr.txt`]. Not a language result.

## Not verified

- Players: 6000.0 Mono, 6000.3 Mono and IL2CPP, 7000.0 IL2CPP (all probes). After the 2026-12-09 crash no Unity runs
  were allowed for this task. Next commands (one Unity at a time, ≥ 25 GB free):
  `python3 scripts/gen-project.py 7000.0.0a23 work-u7/u7000.0 --exclude c12_default_lambda_parameters` after
  `scripts/bootstrap.sh 7000.0.0a23`, then `scripts/player.sh 7000.0.0a23 il2cpp`; on 6000.0 `scripts/player.sh
  6000.0.85f2 mono` and `scripts/player.sh 6000.0.85f2 il2cpp genattr` with `--only c11_generic_attributes`.
- Generic attributes on Unity 7 IL2CPP; lambda default parameters on 6000.x (does not compile there anyway).
- `scripts/negative.sh 7000.0.0a23` (C# 15 syntax without `csc.rsp`, strict `csc.rsp`) was not run; `csc.rsp` itself is
  verified on 7000.0 by `results/u7-cscrsp-test.txt`.
- A Unity 7 project switched to .NET Standard 2.1 (TargetFramework and LangVersion then) [inference only].
- `-langversion:latest` in a package `csc.rsp` (only `preview` was run).
- Registry / git packages (only embedded packages were tested); two packages that each ship a `csc.rsp`.
- GC safety of `ref` fields on Mono / IL2CPP 6000.x beyond the single probe.
- Interceptors through a source generator; `csc.rsp` `-features:InterceptorsNamespaces=...` inside Unity.

## Method

1. **Compilers.** The C# compiler each Editor bundles, run with `-version` and `-langversion:?` (`results/compilers.txt`;
   the list of accepted values is printed in the machine's Korean locale).
2. **Unity's own compiler arguments.** 6000.x: the Bee response file of an ordinary asmdef
   (`Library/Bee/artifacts/*/Boot.rsp`, run as `dotnet exec csc.dll /nostdlib /noconfig /shared @Boot.rsp`).
   7000.0: Unity 7 compiles through MSBuild (`<asmdef>.gen.csproj`, `Sdk="Unity.Sdk"`); `scripts/u7-csc-args.sh` gets the
   exact csc arguments from a design-time MSBuild run with Unity's bundled SDK (`ProvideCommandLineArgs=true`,
   `SkipCompilerExecution=true`), for the Editor (`Debug`) and the player (`StandaloneOSX+Release`) configuration.
3. **Compile matrix** (`scripts/csc-matrix.py`). 88 probe files in `features/`, one feature each, compiled alone (plus
   `features/_Polyfills.cs`) with the bundled compiler and Unity's references, defines and options
   (`results/base-rsp-*.txt`): at Unity's default `-langversion`, at `-langversion:preview`, and at `preview` without the
   polyfill file; interceptor probes once more with `InterceptorsNamespaces` set.
4. **Run matrix.** `scripts/gen-project.py` puts every probe that compiled at `preview` into an embedded package
   (`Packages/com.langprobe.features`: asmdef + `csc.rsp` with `-langversion:preview`), plus the gate assemblies and a
   nullable probe. `scripts/run-editor.sh` lets the Editor compile it (the in-Unity check of the matrix) and runs every
   probe in the Editor; `scripts/player.sh` builds a macOS arm64 player and runs it. A probe returns `ok` only if it
   computed the expected value; exceptions are caught per probe.
5. **Negative checks in Unity** (`scripts/negative.sh`): an asmdef without `csc.rsp` that uses C# 10 / C# 15 syntax, and
   one whose `csc.rsp` sets `-nullable:enable -warnaserror+`.
6. **Polyfill conflicts** (`scripts/polyfill-conflict.sh`, sources in `features-polyfill-conflict/`).
7. **Merge** (`scripts/merge-results.py`, no Unity): `results/features-<version>.tsv`, `results/summary.md`.
8. **Manual** pages listed above, accessed 2026-12-08; Unity SDK files read from the Editor's
   `Resources/Scripting/MSBuild/sdk-nugets/Unity.Sdk.1.0.138.nupkg` (excerpts in `results/u7-msbuild-evidence.txt`).

## Environment

Apple M4 Max, 16 cores, 64 GB, macOS 26.4.1 (arm64). The compile matrix runs each Editor's own `csc.dll` on that
Editor's own `dotnet` host (`scripts/csc-matrix.py` lines 15-20), not the machine's .NET SDK 9.0.202. The machine was shared with about 15 other agents running Unity (load average above
200); nothing here is a timing measurement, so the load does not affect the results.
Players: macOS Standalone arm64, release (not development) build, managed stripping **Minimal**, IL2CPP C++ compiler
configuration **Release**, IL2CPP code generation **OptimizeSpeed**; Unity 7 builds pass `-releaseCodeOptimization`
(the player csc arguments show `/optimize+`). Unity 6 builds set `UserBuildSettings.architecture = ARM64`.

## How to reproduce

```
cd docs/design/2.0/experiments/csharp-language
for v in 6000.0.85f2 6000.3.30f1 7000.0.0a23; do scripts/bootstrap.sh $v; done          # creates work/, work-u7/
scripts/u7-csc-args.sh work-u7/u7000.0 Assets/Boot/Boot.gen.csproj "$PWD/work-u7/csc-args-boot.json"
python3 scripts/make-base-rsp.py 6000.0.85f2 work/u6000.0 work/base-6000.0.rsp      # or copy results/base-rsp-*.txt
python3 scripts/make-base-rsp.py 6000.3.30f1 work/u6000.3 work/base-6000.3.rsp
python3 scripts/make-base-rsp.py 7000.0.0a23 work-u7/u7000.0 work-u7/base.rsp
python3 scripts/csc-matrix.py 6000.0.85f2 work/base-6000.0.rsp results/csc-6000.0.85f2.tsv work/csc-logs-6000.0
python3 scripts/csc-matrix.py 6000.3.30f1 work/base-6000.3.rsp results/csc-6000.3.30f1.tsv work/csc-logs-6000.3
python3 scripts/csc-matrix.py 7000.0.0a23 work-u7/base.rsp results/csc-7000.0.0a23.tsv work-u7/csc-logs
scripts/run-editor.sh 6000.0.85f2; scripts/run-editor.sh 6000.3.30f1; scripts/run-editor.sh 7000.0.0a23
scripts/player.sh 6000.0.85f2 il2cpp     # after gen-project.py ... --exclude c11_generic_attributes
scripts/player.sh 7000.0.0a23 coreclr
scripts/negative.sh 6000.0.85f2
scripts/polyfill-conflict.sh 6000.0.85f2 work/base-6000.0.rsp results/polyfill-conflict-6000.0.85f2.txt
scripts/polyfill-conflict.sh 7000.0.0a23 work-u7/base.rsp results/polyfill-conflict-7000.0.0a23.txt
python3 scripts/merge-results.py
```
Run at most one Unity process at a time. The Unity projects under `work/` and `work-u7/` were deleted after the run;
`work/` keeps the filtered base response files and the per-probe compiler logs. No third-party code or NuGet packages
are used.
