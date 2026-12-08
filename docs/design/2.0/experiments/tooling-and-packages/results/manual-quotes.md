# Manual quotes (cited, accessed 2026-12-08)

The pages were read with a fetch tool that returns page text; quotes are as returned. `docs.unity3d.com/<ver>/Documentation/Manual/*.html`
now redirects (301) to `docs.unity.com/en-us/engine/<ver>/manual/...`.

## Roslyn analyzers and source generators

### Unity 6.0 — "Code analysis and source generation" (overview)
https://docs.unity.com/en-us/engine/6000.0/manual/programming-environment/script-compilation/roslyn-analyzers
- "Both analyzers and source generators are imported as managed plugins to your Unity project."
- "Roslyn analyzers are only compatible with the IDEs that Unity supports."

### Unity 6.0 — "Create and use a Roslyn analyzer"
https://docs.unity.com/en-us/engine/6000.0/manual/programming-environment/script-compilation/roslyn-analyzers/create-roslyn-analyzer
- "Your analyzer must use Microsoft.CodeAnalysis.Csharp 4.3 to work with Unity."
- "create a C# class library project that targets .NET Standard 2.0"
- "Under **Select platforms for plugin**, uncheck **Any Platform**." / "Under **Include Platforms**, uncheck **Editor** and
  **Standalone** and any other checked platforms." / "Create and assign a new label called **RoslynAnalyzer** ... This label
  must match exactly and is case sensitive."
- Diagnostics: "After Unity recompiles scripts, the following warning appears in the Console: `TestScript.cs(8,9): warning
  EX0001: ...`". Code fixes are not covered.

### Unity 6.0 — "Create and use a source generator"
https://docs.unity.com/en-us/engine/6000.0/manual/programming-environment/script-compilation/roslyn-analyzers/create-source-generator
- "Your source generator must use Microsoft.CodeAnalysis.Csharp 4.3 to work with Unity."
- The example implements `ISourceGenerator`; `IIncrementalGenerator` is not mentioned.
- Same plugin settings and `RoslynAnalyzer` label. If the generator is injected into more than one assembly, make the generated
  class `internal`.

### Unity 6.0 — "Analyzer scope and rule set files"
https://docs.unity.com/en-us/engine/6000.0/manual/programming-environment/script-compilation/roslyn-analyzers/analyzer-scope-and-diagnostics
(the 7000.0 page, `.../7000.0/manual/programming-environment/script-compilation/roslyn-analyzers/analyzer-scope-and-diagnostics`,
has the same text and does not mention MSBuild, NuGet or `.globalconfig`)
- "By default, analyzers in the root of the Assets folder apply to all the predefined assemblies in your project: that is, to any
  scripts in the Assets folder or its subfolders that are not part of a custom assembly defined with an assembly definition file."
- "If an analyzer is in a folder that contains an assembly definition file, or one of its subfolders, the analyzer only applies
  to that assembly, and to any other assembly that references it."
- "By using assembly definitions, for example, a package can supply analyzers that only analyze code related to the package"
- "You can create a rule set file named Default.ruleset in the Assets root folder. The rules defined in Default.ruleset apply to
  all predefined assemblies, and all assemblies that are built using assembly definition files."
- "To override the rules in Default.ruleset for a predefined assembly, create a .ruleset file in the root of the Assets folder
  with the naming pattern [PredefinedAssemblyName].ruleset" (only Default, Assembly-CSharp, Assembly-CSharp-firstpass,
  Assembly-CSharp-Editor, Assembly-CSharp-Editor-firstpass are allowed in the Assets root).
- "To override the Default.ruleset for a custom assembly defined with an assembly definition (.asmdef) file, create a dedicated
  rule set file and place it alongside the .asmdef file." "The name of the .ruleset file for a custom assembly does not have to
  match the assembly name."
- "Alternatively, you can use editorconfig file to centralize exclusions. For example, the following .editorconfig in the root
  of a project adjusts the EX0001 warning ... to an error: `root = true` / `[*.cs]` / `dotnet_diagnostic.EX0001.severity = error`"
- `#pragma`, `.globalconfig`, warnings-as-errors and player builds are not mentioned.

### Unity 6.0 — "Additional files for Roslyn analyzers and source generators"
https://docs.unity.com/en-us/engine/6000.0/manual/programming-environment/script-compilation/roslyn-analyzers/additional-files
- "The Unity Editor recognizes files as additional files for Roslyn analyzers if they have the .additionalfile extension and are
  somewhere in the Assets folder or one of its subfolders."
- "files must be named according to the format `Filename.[Analyzer Name].additionalfile`. Files that lack the `[Analyzer Name]`
  component are imported but not passed to the compilation pipeline. The `[Analyzer Name]` component is case-sensitive and must
  match the name of the analyzer the additional file targets."
- "Each compiled assembly receives a list of additional files based on the analyzers running for that assembly definition,
  filtered by the `[Analyzer Name]`."

## MSBuild and NuGet (Unity 7)

### "Script compilation with MSBuild"
https://docs.unity.com/en-us/engine/7000.0/manual/programming-environment/script-compilation/msbuild
- "Compile scripts with MSBuild, the default script compilation pipeline in Unity."
- "Unity compiles scripts with MSBuild by default. MSBuild has native support for NuGet package management, but it's important
  to understand some key limitations that apply to NuGet usage in the context of Unity projects."
- Note: the page is not titled "(Experimental)" any more in the 7000.0 alpha manual.

### "MSBuild compilation in Unity"
https://docs.unity.com/en-us/engine/7000.0/manual/programming-environment/script-compilation/msbuild/unity
- Disable: **Edit > Project Settings > Editor > Script Compilation > Disable MSBuild Compilation**, or the command-line argument
  `-disable-msbuild`. "In either case the Editor must be restarted for the change to take effect."
- Generated files: `Main.EntryPoint.csproj` ("Unity creates this file if missing and never overwrites it"), `global.json`
  (partially), `NuGet.config` (Unity forces `<add key="Unity Source" .../>`), `{project-name}.slnx`, `Assets/**/*.gen.csproj`
  ("Regenerated from assembly definition on every signature change. Don't attempt to manually edit."), `Assets/**/*.csproj`
  without `.gen` ("Manually-authored .csproj files are supported."), `Library/MSBuild/UnityProps/Common/UnityRoslynAnalyzers.props`
  (generated, global analyzers).
- `Directory.Build.props`/`.targets` are "disabled by default and setting `<ImportDirectoryBuildProps>true</ImportDirectoryBuildProps>`
  alone doesn't enable them. To enable them, you must also create the file `ProjectSettings/enableDirectoryBuild.config`." Even
  then, "`Directory.Build.*` is never applied to package projects or to `Main.EntryPoint.csproj`." "Prefer
  `UnityProject.Build.props` for project-wide extensions."
- Analyzers: "add a reference to the analyzer in a `{AssemblyName}.Build.props` file, using `<Analyzer Include="path/to/analyzer.dll"/>`.
  This file is entirely user-authored and Unity never overwrites or modifies it." "`{AssemblyName}.Build.props` is automatically
  imported only by projects that have a direct reference to `{AssemblyName}`." The `RoslynAnalyzer` label still works (DLL under
  `Assets/`; outside any asmdef folder = global; inside one = that assembly and its referencers). In a manually authored .csproj
  an analyzer can be a `<PackageReference>`.
- Limits: only `netstandard2.1` (or opt-in `net10.0` via `enablelastdotnet.config`); one TFM; `FrameworkReference` fails with
  `NETSDK1073`; NuGet restore "bypasses MSBuild `Restore` targets entirely" unless `-disable-nuget-restore`.

### "NuGet package policy"
https://docs.unity.com/en-us/engine/7000.0/manual/programming-environment/script-compilation/msbuild/nuget-policy
- "Unity doesn't support the use of NuGet as an alternative to the Unity Package Manager (UPM) for developing and distributing
  Unity Editor or Engine functionality. When you compile scripts with MSBuild, Unity restricts which NuGet packages your project
  can use and checks every restored package against a policy before it compiles any code."
- "Unity applies the following restrictions to the use of NuGet:
  * Any NuGet package that uses Unity APIs is blocked by the compilation pipeline.
  * Any UPM or Asset Store package that imports a NuGet package is blocked.
  * Unity can block any package that causes functional conflicts with Engine behavior or poses a security risk to users, at its
    discretion."
- MSBU0006: "The package depends on Unity APIs, or redistributes a Unity assembly." — any contributed assembly that "references a
  Unity assembly: `UnityEngine`, `UnityEditor`, or any assembly whose name starts with `UnityEngine.` or `UnityEditor.`" or "is a
  copy of a Unity assembly that the package redistributes". "Unity doesn't reject a package based on its name."
- MSBU0007: "Unity blocks the package by its identity." "The block list is part of the Editor installation ... There's no
  per-project or per-user override, and Unity doesn't publish the contents of the list."
- "Unity checks every package in the resolved dependency graph, not only the packages that your project references directly."
- "You can't opt out of these checks. No MSBuild property, environment variable, or allowlist disables them."
- Bundled BCLs: "If you add your own copy of one of these packages, Unity discards it and uses its own bundled version instead."
  "Unity also resolves a package that depends on a different version of one of these libraries against its own version."
  Pinned: BCL extensions 10.0.8 (e.g. `System.Text.Json`, `System.Collections.Immutable`,
  `Microsoft.Extensions.DependencyInjection.Abstractions`), `System.Runtime.CompilerServices.Unsafe` 6.1.2.

## Enter Play Mode / code reload

### Unity 6.0 — "Configuring how Unity enters Play mode"
https://docs.unity.com/en-us/engine/6000.0/manual/programming-environment/code-reload-serialization/code-reloading-editor/configurable-enter-play-mode
- UI: **Edit > Project Settings > Editor > Enter Play Mode Settings > When entering Play Mode**.
- "To disable domain reloading but enable scene reloading, select **Reload Scene only**." "To disable scene reloading but enable
  domain reloading, select **Reload Domain only**." "To disable both domain reloading and scene reloading, select **Do not reload
  Domain or Scene**."
- "By default Unity performs two significant actions on entering Play mode ...: It reloads the scripting domain to reset the
  application state... It reloads the scene." (The page does not name the default dropdown entry; the Editor's string table has
  "Reload Domain and Scene", see playmode-ui-strings.txt.)

### Unity 7.0 — "Code and scene reload on entering Play mode"
https://docs.unity.com/en-us/engine/7000.0/manual/programming-environment/code-reload-serialization/code-reload/code-reloading-editor
- "By default the Editor reloads the scene as part of the transition from Edit mode to Play mode."
- "The Editor doesn't reload code by default on entering Play mode, but you can configure it to do so."
(The 7000.0 URL `.../code-reload-serialization/code-reloading-editor/configurable-enter-play-mode`, the 6000.0 path, returns 404;
the page moved under `.../code-reload/code-reloading-editor/`.)

### Unity 7.0 — "Enter Play mode without code reload"
https://docs.unity.com/en-us/engine/7000.0/manual/programming-environment/code-reload-serialization/code-reload/code-reloading-editor/domain-reloading
- "Static variables keep their values between Play mode sessions." "Static events keep their registered subscribers between Play
  mode sessions."
- "code reload is also a time-consuming operation ... For this reason, the Editor doesn't perform code reload on entering Play mode
  by default." "If you choose to keep the default configuration with code reload off, you must then reset static state in some
  other way."
- "You can manually reset static state on entry to or exit from Play mode using the lifecycle attributes `[OnEnteringPlayMode]` and
  `[OnExitingPlayMode]` respectively."
- "The `[AutoStaticsCleanup]` and `[NoAutoStaticsCleanup]` attributes use code generation to reset static state automatically on
  entering Play mode." "`[AutoStaticsCleanup]` has an additional requirement: declare the type it applies to, and all that type's
  containing types, `partial` ... Without the `partial` keyword, the analyzer reports error `UAL0012` ..."
- "In neither case does the generator re-run the type's static constructor"
- "When Fast Enter Play Mode (code reload disabled) is enabled, the analyzer is enabled by default. You can override this per
  assembly using a [global config file]." "When enabled, the analyzer emits warnings with the `UAL` prefix, except `UAL0012`, which
  is an error." Codes: UAL0010 (type has static members that need lifecycle attributes), UAL0011, UAL0012, UAL0013 (a static member
  must be marked), UAL0014 (explicit static constructor).
- "You can configure code generation and code analysis settings per assembly using a `.globalconfig` file alongside the assembly."
  Example: `is_global = true`, `build_property.UnityEnableAutoStaticsCleanupCodeGen = true`,
  `build_property.UnityEnableAutoStaticsCleanupAnalysis = false`.
- CoreCLR note: "On CoreCLR, if a class has no explicit static constructor, its static field initializers run only when a static
  field is first read."

### Installed docs (Unity 7000.0.0a23)
`Unity.app/Contents/Resources/Scripting/Managed/UnityEngine.xml`, namespace `Unity.Scripting.LifecycleManagement`: see
`unity7-lifecycle-api.txt` (AutoStaticsCleanup, NoAutoStaticsCleanup, ClearCacheBetweenCodeLoads, OnAssemblyLoaded,
OnAssemblyUnloading, OnCodeDeinitializing, OnCodeInitializing, OnCodeLoaded, OnCodeUnloading). The bundled analyzer
`Unity.app/Contents/Resources/BuildPipeline/Unity.Analyzers/Unity.Analyzers.LongLiving.dll` carries UAL0001..UAL0021 messages
(`unity7-UAL-analyzer-strings.txt`).

### Unity 6.0 — "Enter Play mode with domain reload disabled"
https://docs.unity.com/en-us/engine/6000.0/manual/programming-environment/code-reload-serialization/code-reloading-editor/domain-reloading
- "Static variables keep their values between Play mode sessions." "Static events keep their registered subscribers between Play
  mode sessions."
- "To compensate for this persistence of data between Play mode sessions and enter Play mode with a fresh application state, you
  must reset state in your code." "It's often most efficient to reset state on exiting Play mode rather than on entering."
  "Best practice is to always unregister static event handlers on exiting Play mode."
- "To reset state on entering Play mode for your Player (runtime) scripts, you can use the [RuntimeInitializeOnLoadMethod]
  attribute with the [RuntimeInitializeLoadType.SubsystemRegistration] parameter"; Editor-only code: `[InitializeOnLoad]` +
  `EditorApplication.playModeStateChanged`, or `[InitializeOnEnterPlayMode]`.
