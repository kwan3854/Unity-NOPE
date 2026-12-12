// Builds the regression benchmark players (#97, phase 2): one release (non-development) player per variant, for one
// player configuration. tools/players.py generates the project; CI calls this method through game-ci/unity-builder,
// a workstation through `tools/players.py build`.
//
//   Unity -batchmode -nographics -quit -projectPath <project> -releaseCodeOptimization
//         -executeMethod NOPE.Regression.Player.Editor.RegressionPlayerBuild.Build
//         -regressionConfig mono|il2cpp-release|il2cpp-master|il2cpp-smaller|unity7-coreclr
//         [-regressionVariants Baseline,Candidate] [-regressionOut <dir>] [-regressionTarget linux64|macos|windows64]
//         [-regressionDefines A,B]
//
// Each variant is an assembly with a define constraint (NOPE_REGRESSION_VARIANT_<NAME>) that only its own build sets
// (BuildPlayerOptions.extraScriptingDefines), so both variants live in one project and no player holds two.
// The player is written to <out>/<Variant>/; next to it, build.txt records what was built.
//
// The head-to-head suite's code-size builds (#86 phase 2b, tools/headtohead.py sizes-setup) use two more configurations,
// il2cpp-size-minimal and il2cpp-size-high: IL2CPP Release at the managed stripping level of their name, and
// -regressionDefines, symbols every assembly of the build is compiled with (a game's Scripting Define Symbols:
// NOPE_UNITASK, NOPE_AWAITABLE for the package's backends; separated by commas or semicolons), recorded as build.txt's
// extra_defines. The regression suite uses neither: its builds are as before.
//
// The stripped-player gate (#83, .github/workflows/code-size.yml) builds the size configuration nope's project as Mono
// players too, with mono-stripping-disabled, mono-stripping-minimal and mono-stripping-high: Mono at the managed
// stripping level of their name, read back like the size levels (tools/headtohead.py stripped-measure).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Compilation;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace NOPE.Regression.Player.Editor
{
    public static class RegressionPlayerBuild
    {
        public const string ProductName = "regression";
        public const string VariantDefinePrefix = "NOPE_REGRESSION_VARIANT_";
        private const string ScenePath = "Assets/Scenes/Regression.unity";
        private const string FactsPath = "Assets/StreamingAssets/regression-build.txt";
        private const string VariantsPath = "Assets/Regression/Variants"; // tools/players.py setup: one folder per variant

        private sealed class Config
        {
            public string Name;
            public string Backend;
            public Il2CppCompilerConfiguration? Compiler;
            public Il2CppCodeGeneration? CodeGeneration;
            public ManagedStrippingLevel? Stripping; // null: Unity's default of the backend (below)
        }

        private static readonly Config[] Configs =
        {
            new Config { Name = "mono", Backend = "Mono2x" },
            new Config { Name = "il2cpp-release", Backend = "IL2CPP", Compiler = Il2CppCompilerConfiguration.Release, CodeGeneration = Il2CppCodeGeneration.OptimizeSpeed },
            new Config { Name = "il2cpp-master", Backend = "IL2CPP", Compiler = Il2CppCompilerConfiguration.Master, CodeGeneration = Il2CppCodeGeneration.OptimizeSpeed },
            new Config { Name = "il2cpp-smaller", Backend = "IL2CPP", Compiler = Il2CppCompilerConfiguration.Release, CodeGeneration = Il2CppCodeGeneration.OptimizeSize },
            // Unity 7: the value is looked up by name, so that this file compiles in Unity 6, whose enum lacks it.
            new Config { Name = "unity7-coreclr", Backend = "CoreCLR" },
            new Config { Name = "il2cpp-size-minimal", Backend = "IL2CPP", Compiler = Il2CppCompilerConfiguration.Release, CodeGeneration = Il2CppCodeGeneration.OptimizeSpeed, Stripping = ManagedStrippingLevel.Minimal },
            new Config { Name = "il2cpp-size-high", Backend = "IL2CPP", Compiler = Il2CppCompilerConfiguration.Release, CodeGeneration = Il2CppCodeGeneration.OptimizeSpeed, Stripping = ManagedStrippingLevel.High },
            new Config { Name = "mono-stripping-disabled", Backend = "Mono2x", Stripping = ManagedStrippingLevel.Disabled },
            new Config { Name = "mono-stripping-minimal", Backend = "Mono2x", Stripping = ManagedStrippingLevel.Minimal },
            new Config { Name = "mono-stripping-high", Backend = "Mono2x", Stripping = ManagedStrippingLevel.High },
        };

        public static void Build()
        {
            try
            {
                BuildAll();
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogError("RegressionPlayerBuild: " + e);
                EditorApplication.Exit(1);
            }
        }

        private static void BuildAll()
        {
            var configName = Arg("-regressionConfig") ?? throw new ArgumentException("-regressionConfig is required");
            var config = Array.Find(Configs, c => c.Name == configName)
                         ?? throw new ArgumentException("unknown -regressionConfig " + configName);
            var variants = (Arg("-regressionVariants") ?? "Baseline,Candidate").Split(',');
            var customBuildPath = Arg("-customBuildPath"); // game-ci/unity-builder's output path
            var output = Arg("-regressionOut")
                         ?? (customBuildPath != null ? Path.GetDirectoryName(customBuildPath) : null)
                         ?? throw new ArgumentException("-regressionOut is required");
            var target = Target(Arg("-regressionTarget"));
            output = Path.GetFullPath(output);

            var named = NamedBuildTarget.Standalone;
            var backend = (ScriptingImplementation)Enum.Parse(typeof(ScriptingImplementation), config.Backend);
            PlayerSettings.SetScriptingBackend(named, backend);
            Require(PlayerSettings.GetScriptingBackend(named) == backend, "scripting backend " + backend);
            if (config.Compiler.HasValue)
            {
                PlayerSettings.SetIl2CppCompilerConfiguration(named, config.Compiler.Value);
                Require(PlayerSettings.GetIl2CppCompilerConfiguration(named) == config.Compiler.Value, "IL2CPP compiler configuration " + config.Compiler.Value);
                PlayerSettings.SetIl2CppCodeGeneration(named, config.CodeGeneration.Value);
                Require(PlayerSettings.GetIl2CppCodeGeneration(named) == config.CodeGeneration.Value, "IL2CPP code generation " + config.CodeGeneration.Value);
            }

            // Unity's defaults, stated: Mono players are not stripped, IL2CPP players use Minimal (user code is kept).
            var stripping = config.Stripping
                            ?? (backend == ScriptingImplementation.IL2CPP ? ManagedStrippingLevel.Minimal : ManagedStrippingLevel.Disabled);
            PlayerSettings.SetManagedStrippingLevel(named, stripping);
            if (config.Stripping.HasValue)
            {
                Require(PlayerSettings.GetManagedStrippingLevel(named) == stripping, "managed stripping level " + stripping);
            }

            var extraDefines = (Arg("-regressionDefines") ?? "").Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
            PlayerSettings.productName = ProductName;
            PlayerSettings.companyName = "NOPE";
            // Recorded, not reset: the generated project sets none, and a player whose code a setting de-optimizes must
            // show it (the player refuses to report then, P-13).
            var compilerArguments = string.Join(" ", PlayerSettings.GetAdditionalCompilerArguments(named));
            var defines = PlayerSettings.GetScriptingDefineSymbols(named);
            EnsureScene();

            foreach (var variant in variants)
            {
                var dir = Path.Combine(output, variant);
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
                Directory.CreateDirectory(dir);
                var facts = new StringBuilder();
                void Fact(string key, string value) => facts.Append(key).Append('=').Append(value ?? "").Append('\n');
                Fact("config", config.Name);
                Fact("variant", variant);
                Fact("unity_version", Application.unityVersion);
                Fact("scripting_backend", backend == ScriptingImplementation.Mono2x ? "Mono" : backend.ToString());
                Fact("configuration", config.Compiler.HasValue ? config.Compiler.Value.ToString() : "Release");
                Fact("il2cpp_compiler_configuration", config.Compiler.HasValue ? config.Compiler.Value.ToString() : null);
                Fact("il2cpp_code_generation", config.CodeGeneration.HasValue ? config.CodeGeneration.Value.ToString() : null);
                Fact("managed_stripping", stripping.ToString());
                Fact("editor_code_optimization", CompilationPipeline.codeOptimization.ToString());
                Fact("additional_compiler_arguments", compilerArguments);
                Fact("scripting_defines", defines);
                Fact("variant_defines", string.Join(";", VariantDefines(variant)));
                if (extraDefines.Length > 0) Fact("extra_defines", string.Join(";", extraDefines));
                Fact("target", target.ToString());
                Directory.CreateDirectory(Path.GetDirectoryName(FactsPath));
                File.WriteAllText(FactsPath, facts.ToString());
                AssetDatabase.Refresh();

                var started = DateTime.UtcNow;
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { ScenePath },
                    locationPathName = Path.Combine(dir, Executable(target)),
                    target = target,
                    options = BuildOptions.None, // a release (non-development) player
                    extraScriptingDefines = ExtraDefines(variant, extraDefines),
                });
                var seconds = (DateTime.UtcNow - started).TotalSeconds;
                Fact("result", report.summary.result.ToString());
                Fact("build_seconds", seconds.ToString("0", CultureInfo.InvariantCulture));
                Fact("total_size", report.summary.totalSize.ToString(CultureInfo.InvariantCulture));
                Fact("executable", Executable(target));
                File.WriteAllText(Path.Combine(dir, "build.txt"), facts.ToString());
                Debug.Log("RegressionPlayerBuild: " + config.Name + " " + variant + ": " + report.summary.result + " in "
                          + seconds.ToString("0", CultureInfo.InvariantCulture) + " s -> " + dir);
                if (report.summary.result != BuildResult.Succeeded)
                {
                    throw new InvalidOperationException("the " + variant + " player of " + config.Name + " did not build: " + report.summary.result);
                }
            }
        }

        /// <summary>The build's extra scripting defines: the variant's constraint, then -regressionDefines.</summary>
        private static string[] ExtraDefines(string variant, string[] extraDefines)
        {
            var defines = new List<string> { VariantDefinePrefix + variant.ToUpperInvariant() };
            defines.AddRange(extraDefines);
            return defines.ToArray();
        }

        /// <summary>The symbols the variant's assembly is compiled with: the -define: lines of the csc.rsp that
        /// tools/players.py setup writes next to its asmdef (NOPE_UNITASK, and the Candidate's NOPE_SINCE_* symbols,
        /// #189). The report (tools/players.py read_player_environment) checks them against environment.json's
        /// since_defines, and analyse those against baseline.json's `since`.</summary>
        private static List<string> VariantDefines(string variant)
        {
            var defines = new List<string>();
            var rsp = Path.Combine(VariantsPath, variant, "csc.rsp");
            if (!File.Exists(rsp)) return defines;
            foreach (var line in File.ReadAllLines(rsp))
            {
                const string option = "-define:";
                var text = line.Trim();
                if (text.StartsWith(option, StringComparison.Ordinal))
                {
                    defines.AddRange(text.Substring(option.Length).Split(';'));
                }
            }

            return defines;
        }

        private static BuildTarget Target(string name)
        {
            switch (name)
            {
                case null:
                    return Application.platform == RuntimePlatform.OSXEditor ? BuildTarget.StandaloneOSX
                        : Application.platform == RuntimePlatform.WindowsEditor ? BuildTarget.StandaloneWindows64
                        : BuildTarget.StandaloneLinux64;
                case "linux64": return BuildTarget.StandaloneLinux64;
                case "macos": return BuildTarget.StandaloneOSX;
                case "windows64": return BuildTarget.StandaloneWindows64;
                default: throw new ArgumentException("-regressionTarget is linux64, macos or windows64, not " + name);
            }
        }

        /// <summary>The player's path inside its folder; tools/players.py knows the same names.</summary>
        private static string Executable(BuildTarget target)
        {
            switch (target)
            {
                case BuildTarget.StandaloneOSX: return ProductName + ".app";
                case BuildTarget.StandaloneWindows64: return ProductName + ".exe";
                default: return ProductName + ".x86_64";
            }
        }

        private static void EnsureScene()
        {
            if (File.Exists(ScenePath)) return;
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        private static void Require(bool applied, string what)
        {
            if (!applied) throw new InvalidOperationException(what + " was not applied (read back another value)");
        }

        private static string Arg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            for (var i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == name) return args[i + 1];
            }

            return null;
        }
    }
}
