# Tooling and packages: analyzers, generators, NuGet and play-mode reload (Unity 6000.0, 6000.3, 7000.0)

Research A2, issue #121. Status: complete except the items under "Not done / open".
The brief asked for `results/summary.md`; the agent harness refused to create that file ("return findings as text, not report
files"), so the three summary tables are in this README under "Results".

## Question
What can a **UPM package** ship and depend on in Unity **6000.0.85f2** and **7000.0.0a23** (6000.3.30f1 where cheap):
Roslyn analyzers and source generators, NuGet dependencies; and what are the play-mode domain (code) reload defaults? NOPE 2.0
plans analyzers in the package ("result must be used", "no `?.` on a Unity object"), maybe a source generator, and an
engine-free core that also ships on NuGet.

Labels: **measured** (command + raw file in `results/`), **cited** (URL accessed 2026-12-08, or a file in an installed Editor),
**inference**.

## Environment
- Apple M4 Max, 16 cores, 64 GB, macOS 26.4.1 (arm64), .NET SDK 9.0.202 (builds the probe DLLs). About 15 other agents ran Unity
  on the same machine at the same time, and the disk was nearly full: all timings are noisy.
- Editors: 6000.0.85f2 (Mono Editor, `Mono 6.13.0`), 6000.3.30f1, 7000.0.0a23 (CoreCLR Editor, `.NET 10.0.10-dev`, MSBuild
  script compilation on: `CompilationPipeline.IsUsingMSBuild()=True`). Editor runs: `-batchmode -nographics`, Editor C# Debug.
- Players: macOS arm64, non-development. 6000.0: IL2CPP, C++ compiler configuration Release, code generation OptimizeSpeed,
  managed stripping Minimal. 7000.0: CoreCLR, built with `-releaseCodeOptimization` (stripping Disabled).

## Method
- `analyzer/` is one analyzer + generator source (netstandard2.0). `build-analyzer.sh` builds it once per tag and
  `Microsoft.CodeAnalysis.CSharp` version; the tag is in the assembly name, every diagnostic ID (`P<tag>W1` result must be used,
  `P<tag>W2` `?.` on `UnityEngine.Object`, `P<tag>E1` error, `P<tag>M1..M5` one marker per severity mechanism) and every
  generated type (`ProbeGenerated.Inc_<tag>` from an `IIncrementalGenerator`, `ProbeGenerated.Legacy_<tag>` from an
  `ISourceGenerator`). Each generated type's `Info()` returns what the generator saw: host Roslyn version, assembly, language
  version, parse-option `features`, additional files, selected preprocessor symbols, and all `build_property.*` keys.
- `setup-analyzer-project.sh` builds one project per Editor (layout in the script header):
  tag **A** in a `file:` package next to its asmdef (case a), **T** the same in a **tarball** package (immutable
  `Library/PackageCache` copy; asmdef `autoReferenced: false`), **B** in a package with no asmdef (case b), **C** under `Assets/`
  outside any asmdef folder (case c), and **V38..V59** under `Assets/` built against Roslyn 3.8.0, 4.3.1, 4.4.0, 4.8.0, 4.12.0,
  4.14.0, 5.0.0, 5.6.0, 5.9.0. Assemblies: `AppRef` (references ProbePkgA, ProbePkgT), `AppIndirect` (references AppRef only),
  `AppNoRef`, `ProbePkgPlain` (package, no analyzer), Assembly-CSharp, Assembly-CSharp-Editor. Every assembly has the same
  `Sample.cs`. Severity mechanisms (tag C): M2 `Assets/Default.ruleset`, M3 `<project>/.editorconfig`, M4 `<project>/.globalconfig`,
  M5 `Assets/AppRef/AppRef.ruleset`; tag A: `PAM3` in the package's own `.editorconfig`; `#pragma warning disable PCW1` in
  `PragmaSample.cs`. The `configfiles` phase adds seven more config files, each silencing one `PV43*` ID.
- Scope is read three ways: `CompilationPipeline.GetAssemblies()[i].compilerOptions` (ASM rows; empty on Unity 7, whose inputs
  live in MSBuild files), the generated types found by reflection in each loaded assembly (GEN rows), and the compiler
  diagnostics in the Editor log (plus the Bee `.rsp` files on 6000 and the `*.gen.props` / `.sarif` files on 7000).
- Part 2: `build-dummy.sh` builds `Dummy.Core` / `Dummy.Plugin` DLLs and a local NuGet feed (`Dummy.Core` 1.2.3 and
  `Dummy.UsesUnity` 1.0.0, which references `UnityEngine.CoreModule`); `setup-nuget-project.sh` switches one project between
  scenarios (header of the script); `run-nuget.sh` runs one scenario and `NugetProbe.Report` records defines, references, the
  loaded assembly per name with its path, and calls into each assembly.
- Part 3: `unity/Editor/PlayModeProbeDriver.cs` enters Play Mode twice under each setting (forcing a fresh domain before each
  setting), `unity/Runtime/ReloadProbe.cs` (Assembly-CSharp) and `unity/PkgPlain/PkgStatics.cs` (package assembly) count calls
  and static-event subscribers per session; on Unity 7 `unity/U7Statics` adds an `[AutoStaticsCleanup]` sample and
  `run-u7-statics-lint.sh` compiles `unity/U7Lint` (one example per UAL rule) under five configurations.
  `fresh-defaults.sh` runs `-createProject` and reads the settings back through the API.

## Reproduce
```
./build-analyzer.sh                          # work/analyzers/*.dll
./run-analyzers.sh 6000.0.85f2 import        # also: report | playmode | player | errplayer | erreditor | configfiles
./run-analyzers.sh 7000.0.0a23 import        # same phases; player = CoreCLR
./run-u7-statics-lint.sh root                # none | asmdef | root | root-manualkey | props (Unity 7 only)
./fresh-defaults.sh 6000.0.85f2              # and 6000.3.30f1, 7000.0.0a23
./build-dummy.sh
./run-nuget.sh 6000.0.85f2 base              # scenarios: base dup-embed dup-embed-diff identity (+ Unity 7: nuget-*)
./run-cost.sh 6000.0.85f2 5                  # compile cost; refuses unless load < 8, >= 25 GB free, no other Unity
python3 tools/summarize-report.py results/<ver>-report.txt
```
Third-party code is restored at run time and not committed: Microsoft.CodeAnalysis.CSharp (MIT, NuGet),
CSharpFunctionalExtensions 3.7.0 (MIT; NuGet and the OpenUPM repackage `org.nuget.csharpfunctionalextensions`),
Microsoft.Bcl.AsyncInterfaces / System.Runtime.CompilerServices.Unsafe (MIT, NuGet). Large reports were reduced for commit with
`tools/trim-report.py` and `tools/compact-diagnostics.py`; the full files are under `work*/full-results/` (git-ignored).
Paths in `results/` are shortened to `<topic>/` (this directory) and `<home>/`. The Unity projects the scripts generate under
`work/` and `work-u7/` were deleted after the runs; every script re-creates its project.

## Results

### Table 1: analyzers and source generators shipped by a package

| Question | 6000.0.85f2 (Bee, Mono Editor) | 7000.0.0a23 (MSBuild, CoreCLR Editor) | Label, evidence |
|---|---|---|---|
| Bundled Roslyn | 4.3.1 (`Microsoft.CodeAnalysis` 4.3.0.0); 6000.3.30f1 the same | 5.6.0-2 (5.6.0.0), .NET SDK 10.0.303, Unity.Sdk 1.0.138 | measured, `roslyn-versions.txt` |
| Language version seen by a generator | C# 9 | C# 14 | measured, `<ver>-report.txt` (`lang=`) |
| Highest `Microsoft.CodeAnalysis.CSharp` that loads (tested 3.8.0 … 5.9.0) | 4.3.1 | 5.6.0 | measured, `<ver>-diagnostics.txt` |
| Too new | `warning CS9057: The analyzer assembly '…V44.dll' references version '4.4.0.0' of the compiler, which is newer than the currently running version '4.3.0.0'.` The whole DLL is skipped: no diagnostics, no generated code. Same for 4.8 … 5.9 | `warning CS9057: Analyzer assembly '…V59.dll' cannot be used because it references version '5.9.0.0' of the compiler, which is newer than the currently running version '5.6.0.0'.` | measured |
| `ISourceGenerator` / `IIncrementalGenerator` | both run (the 3.8.0 build has only `ISourceGenerator`) | both run | measured, GEN rows |
| Generated code in the Editor | callable from user code (`ProbeGenerated.Inc_C.Info()` compiles) and visible by reflection | same | measured |
| Generated code in a player | present in the IL2CPP player (`6000.0.85f2-player-IL2CPP.txt`) | present in the CoreCLR player (`7000.0.0a23-player-CoreCLR.txt`) | measured |
| Warnings in the batch log (= Console) | `path(l,c): warning PAW1: …`; warnings inside **immutable** packages (tarball, Unity packages in `Library/PackageCache`) are not printed, `file:` packages are | printed everywhere, including Unity's own packages (a global analyzer gave `PBW2` in 9 Unity packages) | measured, `<ver>-diagnostics.txt` |
| Error-severity diagnostic | fails the Editor compile (`Scripts have compiler errors.`) and, in player-only code (`#if !UNITY_EDITOR`), the player build (`Error building Player because scripts had compiler errors`) | same, both | measured, `<ver>-erreditor.txt`, `<ver>-errplayer.txt` |
| Code fixes | not run by the Editor; the manual says analyzers are "only compatible with the IDEs that Unity supports" | same; the generated `.gen.csproj` files import the analyzer items, so an IDE that loads them gets the same analyzers | cited / inference |
| `#pragma warning disable` | honoured | honoured | measured |
| `Assets/Default.ruleset` | honoured in every assembly, packages included | honoured (`<CodeAnalysisRuleSet>`) | measured (M2) |
| `*.ruleset` next to an asmdef | replaces `Default.ruleset` for that assembly | same | measured (M5) |
| `.editorconfig` (project root, `Assets/`, package) | **ignored**: never passed to csc (contradicts the manual's example) | honoured, path-based (SDK discovery); a package's own `root = true` file shields its sources from the project one | measured (M3, PAM3, configfiles M4) |
| `.globalconfig` (dot file) at the project root or in `Assets/` | ignored | honoured by the nearest-above rule, so `Assets/.globalconfig` reaches Assets assemblies and the project-root one reaches packages too | measured (M4, configfiles W1) |
| `Assets/Default.globalconfig` | honoured in every assembly, packages included (`/analyzerconfig:`) | honoured | measured (configfiles M3) |
| `<Any>.globalconfig` next to an asmdef, also in a package | honoured; **replaces** `Default.globalconfig` for that assembly | same | measured (configfiles M2, M5) |
| `.globalconfig` (dot file) next to an asmdef (the form the 7000 manual shows) | ignored | passed twice (Unity's `EditorConfigFiles` item + SDK discovery): `MultipleGlobalAnalyzerKeys … It has been unset.` Every key in it is lost | measured (configfiles M1, `statics-lint-asmdef`) |
| Other `*.globalconfig` in the `Assets/` root | rejected: `The root folder may contain only these .globalconfig files: Default.globalconfig, Assembly-CSharp.globalconfig, Assembly-CSharp-firstpass.globalconfig, Assembly-CSharp-Editor.globalconfig, and Assembly-CSharp-Editor-firstpass.globalconfig.` | same | measured |
| Scope (a): DLL in a package folder **with** asmdef | that assembly and every assembly that references it, transitively (AppRef, AppIndirect, Assembly-CSharp, -Editor); not AppNoRef or other packages | same (through `<Asm>.Analyzers.gen.props`, imported by referencers) | measured, ASM + GEN rows |
| Scope (b): package folder **without** asmdef | **every** assembly in the project, including 60 Unity package assemblies | same, 76 Unity package assemblies | measured |
| Scope (c): `Assets/` outside any asmdef folder | **every** assembly as in (b); the manual says "all the predefined assemblies" | same | measured, contradicts the manual |
| Additional files `Name.[Analyzer].additionalfile` | passed per analyzer name, **also from package folders** (manual: Assets only); a file without the analyzer name is not passed; Unity adds `<Asm>.UnityAdditionalFile.txt` | same; Unity adds `ProjectPath.UnityAdditionalFile.txt` | measured |
| `RoslynAnalyzer` label across install types | `file:` package and tarball (immutable PackageCache copy): works | same; the label still works under MSBuild | measured; registry and git **not measured** (inference: same PackageCache path, label is in the shipped `.meta`) |
| `csc.rsp` next to an asmdef | `-define` and `-features:InterceptorsNamespaces=…` reach that assembly's compile and its generators | same; a package's `InterceptorsNamespaces` **replaces** Unity's defaults (`Unity.Burst.Interceptors`, `Microsoft.Extensions.Validation.Generated`) for that assembly | measured (`features=` in GEN rows) |
| `build_property.*` visible to generators | none (0 keys) | 6-8 keys: `RootNamespace` (from the asmdef), `ProjectDir`, any `CompilerVisibleProperty` | measured |
| Package `{Asm}.Build.props` | not applicable | imported **only into projects that reference** the asmdef, not into the package's own project (AppRef saw `ProbeSettingPkgA` and the `ProbePkgA.FromBuildProps` interceptor namespace, ProbePkgA did not) | measured, matches the manual |
| `UnityProject.Build.props` | not applicable | Assets projects only (Assembly-CSharp, AppRef, AppNoRef saw it; ProbePkgA/Plain/T and Unity packages did not) | measured |
| `Directory.Build.props`, analyzer as `PackageReference` | not applicable | off by default (`ProjectSettings/enableDirectoryBuild.config`), "never applied to package projects"; `PackageReference` analyzers only in a hand-written `.csproj` | cited, MSBuild page; not measured |
| Unity's own analyzers / generators | Unity.SourceGenerators, Properties, UIToolkit | + `Unity.Analyzers.Common` (UAC…) and `Unity.Analyzers.LongLiving` (UAL…), BCL generators | measured, `<ver>-compiler-inputs.txt` |
| Compile cost of one 3-line assembly, without / with the probe DLL (2 generators + 4 analyzers) | **invalid: taken under load average > 200** (`6000.0.85f2-compile-cost.tsv`, 3 rounds, kept as a record only) | **invalid: taken under load average > 200**; the run was stopped after the warm-up launch, no rows (`7000.0.0a23-compile-cost.tsv`) | not measured; re-run `run-cost.sh` on a quiet machine (see Not done / open) |

### Table 2: what a UPM package can do with a NuGet dependency

| Case | 6000.0.85f2 | 7000.0.0a23 | Evidence |
|---|---|---|---|
| Package `package.json` depends on `org.nuget.csharpfunctionalextensions` 3.7.0 (OpenUPM), scoped registry in the project manifest | works, no warning (6000.3.30f1: also no warning); the DLL's `.meta` has `isExplicitlyReferenced: 0`, so every predefined assembly references it too | works in batch mode, with one log line: `Package 'org.nuget.csharpfunctionalextensions': Your security settings don't allow packages from unrecognized publishers. For more details, check the Package Manager window (Window > Package Management -> Package Manager).` | measured, `<ver>-nuget-base.txt` |
| asmdef `overrideReferences` + `precompiledReferences: ["CSharpFunctionalExtensions.dll"]` | compiles; call returns 42 | same (Unity 7 adds `System.Runtime.CompilerServices.Unsafe.dll`) | measured |
| `versionDefines` on the `org.nuget.*` package name | define set | define set | measured |
| `versionDefines` on a plain DLL in `Assets/Plugins` or on an assembly name | **not** set (only package names and `Unity` resolve) | not set | measured |
| Embed a DLL that another package also embeds (same name; identical or different builds) | **no error, no warning**; one copy is loaded, the pick changed between runs (embed1, embed2, embed1) | no error, no warning (embed1) | measured, `<ver>-nuget-dup-embed*.txt` (3 runs on 6000, one from a deleted `Library/`; run 1 of dup-embed-diff in `work/full-results/`) |
| Source asmdef named `Dummy.Core` (UPM) + `Assets/Plugins/Dummy.Core.dll` | `error CS1704: An assembly with the same simple name 'Dummy.Core' has already been imported. Try removing one of the references (e.g. '…/Assets/Plugins/Dummy.Core.dll') or sign them to enable side-by-side.` plus CS0436 warnings | the same CS1704 (the DLL path is Unity's copy in `~/Library/Caches/com.unity3d.UnityEditor/msbuild/UnityPackageAssemblyCache/`) | measured, `<ver>-nuget-identity.txt` |
| Depend on a NuGetForUnity-installed DLL | not measured | not measured | inference: it is a plain DLL under `Assets/`; a package cannot name it as a dependency and `versionDefines` cannot see it (row above), only `precompiledReferences` by file name |
| Project `PackageReference` (`UnityProject.Build.props` + nuget.org in `NuGet.config`) | not applicable | Unity keeps added `NuGet.config` sources; restore and compile work; **but in the Editor the NuGet DLL is not loadable**: `Unable to resolve reference 'CSharpFunctionalExtensions'. Is the assembly missing or incompatible with the current platform?` and `FileNotFoundException` on the call (it is only in `Library/MSBuild/artifacts/Publish/Debug/`); Burst's resolver fails the same way. A second launch of the unchanged project gives the same result | measured, `7000.0.0a23-nuget-nuget-only.txt`, `…-nuget-only-rerun.txt` |
| Same NuGet package also present from OpenUPM | not applicable | the OpenUPM copy is the one loaded, calls work | measured, `7000.0.0a23-nuget-nuget-project.txt` |
| NuGet package whose DLL references `UnityEngine.CoreModule` | not applicable | blocked: `error MSBU0006: NuGet package 'Dummy.UsesUnity' 1.0.0 references Unity APIs (UnityEngine.CoreModule) from 'Dummy.UsesUnity.dll', but this is not allowed. Distribute code that uses Unity APIs as an Asset Store or UPM package instead of a NuGet package.` | measured, `7000.0.0a23-nuget-nuget-unity.txt` |
| NuGet `Dummy.Core` + UPM source asmdef `Dummy.Core` | not applicable | `error CS1704 … ('<home>/.nuget/packages/dummy.core/1.2.3/lib/netstandard2.0/Dummy.Core.dll')` | measured, `7000.0.0a23-nuget-nuget-identity.txt` |
| Package `NuDep.Build.props` adds `<PackageReference Include="Dummy.Core">` | not applicable | **not blocked** (the policy says it is); the reference reaches referencing projects (Assembly-CSharp) but not the package's own project, and the DLL is not loadable in the Editor | measured, `7000.0.0a23-nuget-nuget-in-package.txt` |
| `PackageReference` Unsafe 6.0.0 + Bcl.AsyncInterfaces 8.0.0, and a UPM package embedding Bcl.AsyncInterfaces 9.0.0 | not applicable | no error or warning; the Editor loaded Unsafe 10.0.0.0 from `CoreCLR/lib` and Bcl.AsyncInterfaces **9.0.0.0 from the UPM package** although Unity ships 10.0.0.8 | measured, `7000.0.0a23-nuget-nuget-bcl.txt` |

### Table 3: Enter Play Mode defaults and static state

| | 6000.0.85f2 | 6000.3.30f1 | 7000.0.0a23 | Evidence |
|---|---|---|---|---|
| `-createProject`: `EditorSettings.asset` (enabled / options) | 1 / 0 (serializedVersion 15) | 1 / 0 (15) | 1 / 1 (16) | measured, `<ver>-fresh-defaults.txt` |
| Same project read back through the API | `False` / `None` | `False` / `None` | `True` / `DisableDomainReload` | measured |
| Effective setting, UI wording | "Reload Domain and Scene" | "Reload Domain and Scene" | "Reload Scene only" (code is not reloaded) | measured + `playmode-ui-strings.txt` |
| Hub templates (`EditorSettings.asset` inside the template tarballs) | 2D, 3D, 3D HDRP: 0 / 3 (reload on) | 2D: 1 / 1 (domain reload **off**); 3D, HDRP: 0 / 3 | 2D, URP blank: 1 / 1 (off) | measured, `template-editorsettings.txt` |
| Dropdown entries | Reload Domain and Scene / Reload Scene only / Reload Domain only / Do not reload Domain or Scene | same | Reload **Code** and Scene / Reload Scene only / Reload **Code** only / Do not reload **Code** or Scene | measured (Editor string tables) |
| Static counter and static event, two play sessions, reload on | 1 / 1 and 1 / 1 | not run | 1 / 1 and 1 / 1 | measured, `<ver>-playmode.txt` |
| Reload off ("Reload Scene only" or "Do not reload …") | session 2: counter 2, 2 subscribers, in Assembly-CSharp **and** the package assembly | not run | same | measured |
| `[RuntimeInitializeOnLoadMethod(SubsystemRegistration)]` reset | works | not run | works | measured |
| `[AutoStaticsCleanup]` on a `partial` type | not available | not available | counter and event reset (1 / 1 in session 2) while unmarked statics leak | measured |
| Statics analyzer (UAL) with no configuration | – | – | **silent** although code reload is off; the manual says it is "enabled by default" then | measured, `statics-lint-none.txt` |
| UAL with `UnityEnableAutoStaticsCleanupAnalysis = true` in the project-root `.globalconfig` | – | – | UAL0010, UAL0013 (×3), UAL0012 (error) | measured, `statics-lint-root-manualkey.txt` |
| … plus `UnityEnableLongAutoStaticsCleanupUsageAnalysis = true` (or both as MSBuild properties + `CompilerVisibleProperty` in `UnityProject.Build.props`) | – | – | adds UAL0015 (static-ctor side effect) and UAL0019 (attribute on the type); UAL0014 never fired | measured, `statics-lint-root.txt`, `-props.txt` |
| Keys in a `.globalconfig` next to the asmdef (manual's form) | – | – | lost to `MultipleGlobalAnalyzerKeys`; no UAL | measured, `statics-lint-asmdef.txt` |
| `[AutoStaticsCleanup]` on a non-`partial` type, analysis off | – | – | plain `error CS0260: Missing partial modifier on declaration of type 'NotPartial'; another partial declaration of this type exists` (the generator runs regardless) | measured, `statics-lint-none.txt` |

## Findings

Part 1 (analyzers, generators)
1. **measured** Roslyn caps: 4.3.x on 6000.0/6000.3, 5.6.x on 7000.0a23. One DLL built against `Microsoft.CodeAnalysis.CSharp`
   4.3.1 loads on all three Editors, runs both generator kinds and reaches IL2CPP and CoreCLR players. Anything newer than the
   host is dropped as a whole with only a CS9057 warning, so a too-new build fails silently apart from that line.
2. **measured, contradicts the manual** Placement decides reach: a DLL next to a package asmdef reaches that assembly and every
   assembly that references it, transitively (including Assembly-CSharp through auto-referencing); a DLL in a package without an
   asmdef or in `Assets/` outside an asmdef reaches every assembly, Unity's packages included (60 on 6000.0, 76 on 7000.0). On
   Unity 7 such a global analyzer's warnings then show up inside Unity's packages. **inference** A package should ship its
   analyzer next to its runtime asmdef.
3. **measured** Severity control that works on both Editors: `#pragma`, `Assets/Default.ruleset`, a `.ruleset` next to an
   asmdef, `Assets/Default.globalconfig`, and a non-hidden `<Name>.globalconfig` next to an asmdef (packages included). The asmdef
   file replaces the Default file; it is not merged. `.editorconfig` and dot-file `.globalconfig` work only on Unity 7, and on
   Unity 7 a dot-file `.globalconfig` next to an asmdef is read twice and all its keys are dropped (`MultipleGlobalAnalyzerKeys`).
   **inference** A package that wants to ship default severities can ship `<Name>.globalconfig` beside its asmdef; it only
   affects that package's own assembly, so user code needs `Default.globalconfig` or a ruleset.
4. **measured** Errors from an analyzer fail the Editor compile and the player build on both Editors; there is no "warnings as
   errors in players only" mechanism other than `#if` code. Warnings in immutable packages are hidden on 6000.0 only.
5. **measured** Generators see per-asmdef `csc.rsp` `-define`/`-features` on both Editors, so a package can opt its own assembly
   into interceptors (`InterceptorsNamespaces`) through `csc.rsp`; on 7000 this replaces Unity's default interceptor namespaces
   for that assembly. Only Unity 7 exposes `build_property.*` (and `{Asm}.Build.props` reaches referencing projects only).
6. **cited / not measured** Registry and git installs of the label: not reproduced (no local registry); the tarball case, which
   uses the same immutable `Library/PackageCache` path, works.

Part 2 (NuGet)
7. **measured** The workable route on both Editors is an OpenUPM `org.nuget.*` repackage as a `package.json` dependency plus a
   scoped registry in the user's manifest. On 7000.0a23 it prints the "unrecognized publishers" line but installs and runs in batch
   mode. **cited** The setting is **Project Settings > Package Manager**, package security threshold, three levels: "Accept
   packages from Unity, Asset Store, or my organizations" (**default**, "the most restrictive"), "Accept all signed packages",
   "Accept any package"; command-line `-packageSecurityPolicy`
   (https://docs.unity.com/en-us/engine/7000.0/manual/packages-list/upm-signature-lp/upm-pkg-sec-settings, and
   `.../packages-list/upm-errors`, "Starting with Unity 6.7 … configurable trust policy"). **measured** New 7000 projects get an
   encoded `ProjectSettings/PackageManager.policy` (120 bytes). **inference** On a default 7000 project an interactive install of
   an OpenUPM package is expected to hit the Security Conflict dialog; the batch path did not block.
8. **measured** Duplicate DLL names across packages are silent on both Editors (one copy wins at random); identity clashes between a
   source asmdef and a DLL (from a package, `Assets/Plugins` or NuGet) are CS1704 compile errors.
9. **measured** Unity 7 project-level NuGet: `PackageReference` restores and compiles, Unity's MSBU0006 check works, but the
   restored DLL is not loaded by the Editor in 0a23 (FileNotFound), and a package's `{Asm}.Build.props` can inject a
   `PackageReference` into referencing projects without being blocked. **inference** NuGet is not yet a usable channel for a UPM
   package's dependencies; ship engine-free code as source or as a DLL inside the UPM package.

Part 3 (reload)
10. **measured** 6000.0 and 6000.3 new projects reload the domain; 7000.0 new projects and the 6000.3 / 7000.0 2D templates do not.
    Statics in package assemblies leak across play sessions exactly like Assembly-CSharp's when reload is off, on both Editors.
11. **measured** Unity 7 replaces "domain" by "code" in the UI, keeps `EnterPlayModeOptions.DisableDomainReload`, and offers
    `[AutoStaticsCleanup]` (code-generated reset, needs `partial`) plus the UAL analyzer, which is off unless
    `build_property.UnityEnableAutoStaticsCleanupAnalysis` (and `…LongAutoStaticsCleanupUsageAnalysis` for UAL0015/0019) is set
    in a `.globalconfig` that is not next to the asmdef, or as a `CompilerVisibleProperty`. **cited** What library authors are told:
    "If you choose to keep the default configuration with code reload off, you must then reset static state in some other way",
    via `[OnEnteringPlayMode]` / `[OnExitingPlayMode]` or `[AutoStaticsCleanup]` (`results/manual-quotes.md`).
12. **inference** A NOPE 2.0 package must assume reload off on every Editor: either keep no mutable statics, reset them in
    `SubsystemRegistration` (works on 6000 and 7000), or add `[AutoStaticsCleanup]` behind `#if UNITY_7000_0_OR_NEWER` with
    `partial` types.

## Files
- Scripts: `build-analyzer.sh`, `build-dummy.sh`, `setup-analyzer-project.sh`, `setup-nuget-project.sh`, `run-analyzers.sh`,
  `run-nuget.sh`, `run-cost.sh`, `run-u7-statics-lint.sh`, `fresh-defaults.sh`, `_common.sh`, `tools/*.py`.
- Sources: `analyzer/`, `dummy/`, `unity/` (Editor, Runtime, PkgPlain, Nuget, Fresh, U7Statics, U7Lint).
- Results: `results/` (raw, reduced where noted), `results/manual-quotes.md` (all cited text with URLs).

## Not done / open
- **Timing (quiet machine needed):** compile cost (Table 1, last row) is invalid for both Editors: the 2026-12-08 runs were taken
  under load average > 200 and the Unity 7 run was stopped for lack of disk. Command, one Editor at a time, nothing else running:
  `./build-analyzer.sh && ./run-cost.sh 6000.0.85f2 5 && ./run-cost.sh 7000.0.0a23 5`. `run-cost.sh` refuses to start when the
  1-minute load average is above 8, less than 25 GB are free, or another Unity Editor runs, and writes `uptime` before and after
  plus the load at each launch into the TSV. It needs only `work/analyzers/Probe.Analyzers.G.dll` (kept, 276 kB); it creates and
  imports its own project (about 250 MB per Editor; delete `work*/<ver>-cost/` afterwards). No prebuilt player is involved.
- Registry and git installs of an analyzer package, and a NuGetForUnity-installed DLL: not reproduced.
- 6000.3.30f1: only Roslyn version, fresh defaults, templates and the NuGet base scenario; no analyzer or play-mode runs.
- The "unrecognized publishers" check was seen only in batch mode (in the two Unity 7 launches that resolved packages); the
  interactive Security Conflict dialog and the effect of the threshold setting were not exercised.
- Unity 7 project-level NuGet: whether a restored DLL becomes loadable in an interactive Editor session or a later alpha is open;
  in 0a23 batch mode it never loaded (two launches).
- Console window (GUI) not inspected; "Console" above means the Editor log in batch mode.
- The 6000.0 IL2CPP player build failed once with a full disk (`clang … failed to write the following output files`); the
  retry succeeded. Its script compile was cached, so `6000.0.85f2-player-IL2CPP-diagnostics.txt` is nearly empty.
