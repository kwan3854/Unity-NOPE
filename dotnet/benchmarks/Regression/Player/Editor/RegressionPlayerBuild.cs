// Builds the regression benchmark players (#97, phase 2): one release (non-development) player per variant, for one
// player configuration. tools/players.py generates the project; CI calls this method through game-ci/unity-builder,
// a workstation through `tools/players.py build`.
//
//   Unity -batchmode -nographics -quit -projectPath <project> -releaseCodeOptimization
//         -executeMethod NOPE.Regression.Player.Editor.RegressionPlayerBuild.Build
//         -regressionConfig mono|il2cpp-release|il2cpp-master|il2cpp-smaller|unity7-coreclr
//         [-regressionVariants Baseline,Candidate] [-regressionOut <dir>]
//         [-regressionTarget linux64|macos|windows64|webgl] [-regressionDefines A,B]
//         [-regressionBuildLog <path>]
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
//
// The head-to-head suite's WebGL players (#214) are il2cpp-release built with -regressionTarget webgl: the same IL2CPP
// settings, applied to the WebGL build target. A WebGL player is a folder (web/: index.html, Build/, StreamingAssets/)
// that a browser runs; tools/headtohead.py players-run --browser serves it and runs it in headless Chrome. Its build
// is uncompressed, so that a plain local server serves it and its .wasm reads byte for byte, with the code
// optimization Runtime Speed (the WebGL counterpart of OptimizeSpeed). IL2CPP keeps no BackUpThisFolder for WebGL, so
// the linker's assemblies (Library/Bee/artifacts/WebGL/ManagedStripped) are copied to <dir>/Managed after each build:
// the post-build check reads which variant, harness and libraries each player holds from there, as from a desktop
// player's Managed folder. The facts add the WebGL settings, prefixed webgl_.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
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
            var exitCode = 0;
            BuildLogCapture log = null;
            try
            {
                log = BuildLogCapture.Start(Arg("-regressionBuildLog"), ResolveOutputDir(required: false));
                BuildAll(log);
            }
            catch (Exception e)
            {
                Debug.LogError("RegressionPlayerBuild: " + e);
                exitCode = 1;
            }
            finally
            {
                log?.Dispose();
            }

            EditorApplication.Exit(exitCode);
        }

        private static string ResolveOutputDir(bool required)
        {
            var customBuildPath = Arg("-customBuildPath"); // game-ci/unity-builder's output path
            var output = Arg("-regressionOut")
                         ?? (customBuildPath != null ? Path.GetDirectoryName(customBuildPath) : null);
            if (output == null)
            {
                if (required) throw new ArgumentException("-regressionOut is required");
                return null;
            }

            return Path.GetFullPath(output);
        }

        private static void BuildAll(BuildLogCapture log)
        {
            var configName = Arg("-regressionConfig") ?? throw new ArgumentException("-regressionConfig is required");
            var config = Array.Find(Configs, c => c.Name == configName)
                         ?? throw new ArgumentException("unknown -regressionConfig " + configName);
            var variants = (Arg("-regressionVariants") ?? "Baseline,Candidate").Split(',');
            var output = ResolveOutputDir(required: true);
            var target = Target(Arg("-regressionTarget"));

            var named = NamedBuildTarget.FromBuildTargetGroup(BuildPipeline.GetBuildTargetGroup(target));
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
            var web = target == BuildTarget.WebGL ? WebSettings() : null;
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
                if (web != null)
                {
                    foreach (var pair in web) Fact(pair.Key, pair.Value);
                }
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
                if (target == BuildTarget.WebGL && report.summary.result == BuildResult.Succeeded)
                {
                    Fact("managed_from", CopyStrippedAssemblies(Path.Combine(dir, "Managed")));
                }

                File.WriteAllText(Path.Combine(dir, "build.txt"), facts.ToString());
                Debug.Log("RegressionPlayerBuild: " + config.Name + " " + variant + ": " + report.summary.result + " in "
                          + seconds.ToString("0", CultureInfo.InvariantCulture) + " s -> " + dir);
                if (report.summary.result != BuildResult.Succeeded)
                {
                    log?.WriteReportErrors(report);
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
                case "webgl": return BuildTarget.WebGL;
                default: throw new ArgumentException("-regressionTarget is linux64, macos, windows64 or webgl, not " + name);
            }
        }

        /// <summary>The player's path inside its folder; tools/players.py knows the same names.</summary>
        private static string Executable(BuildTarget target)
        {
            switch (target)
            {
                case BuildTarget.StandaloneOSX: return ProductName + ".app";
                case BuildTarget.StandaloneWindows64: return ProductName + ".exe";
                case BuildTarget.WebGL: return WebFolder;
                default: return ProductName + ".x86_64";
            }
        }

        /// <summary>The folder of a WebGL player inside its variant's folder (index.html, Build/, StreamingAssets/).
        /// Unity names the files in Build/ after it: web.loader.js, web.framework.js, web.wasm, web.data.</summary>
        public const string WebFolder = "web";

        /// <summary>Where IL2CPP's linker writes a build's assemblies: a ManagedStripped folder under this one
        /// (Library/Bee/artifacts/WebGL/ManagedStripped in 6000.0).</summary>
        private const string BeeArtifacts = "Library/Bee/artifacts";

        /// <summary>
        /// The WebGL settings of a measured player (#214), set and read back, as the facts record them: no compression
        /// (players-run serves the files as they are), no data caching (every launch loads the build afresh, as a new
        /// process does), no decompression fallback, Runtime Speed code optimization. The rest is Unity's default,
        /// recorded: exception support, threads (none in a WebGL player: the head-to-head suite leaves its
        /// thread-affinity probes out), WebAssembly 2023, the memory settings.
        /// </summary>
        private static List<KeyValuePair<string, string>> WebSettings()
        {
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
            Require(PlayerSettings.WebGL.compressionFormat == WebGLCompressionFormat.Disabled, "WebGL compression Disabled");
            PlayerSettings.WebGL.dataCaching = false;
            PlayerSettings.WebGL.decompressionFallback = false;
            var optimization = SetWebCodeOptimization("RuntimeSpeed");
            return new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("webgl_code_optimization", optimization),
                new KeyValuePair<string, string>("webgl_compression", PlayerSettings.WebGL.compressionFormat.ToString()),
                new KeyValuePair<string, string>("webgl_exception_support", PlayerSettings.WebGL.exceptionSupport.ToString()),
                new KeyValuePair<string, string>("webgl_threads", PlayerSettings.WebGL.threadsSupport.ToString()),
                new KeyValuePair<string, string>("webgl_wasm2023", PlayerSettings.WebGL.wasm2023.ToString()),
                new KeyValuePair<string, string>("webgl_memory_growth", PlayerSettings.WebGL.memoryGrowthMode.ToString()),
                new KeyValuePair<string, string>("webgl_maximum_memory_mb", PlayerSettings.WebGL.maximumMemorySize.ToString(CultureInfo.InvariantCulture)),
                new KeyValuePair<string, string>("webgl_data_caching", PlayerSettings.WebGL.dataCaching.ToString()),
            };
        }

        /// <summary>The Code Optimization of the WebGL build settings, which the WebGL module's Editor extension holds
        /// (UnityEditor.WebGL.UserBuildSettings.codeOptimization): set by name through reflection, so that this file
        /// compiles in an Editor without the module, and read back.</summary>
        private static string SetWebCodeOptimization(string value)
        {
            var type = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("UnityEditor.WebGL.UserBuildSettings", false))
                .FirstOrDefault(t => t != null)
                ?? throw new InvalidOperationException("UnityEditor.WebGL.UserBuildSettings is missing: is the WebGL module installed?");
            var property = type.GetProperty("codeOptimization", BindingFlags.Public | BindingFlags.Static)
                ?? throw new InvalidOperationException("UnityEditor.WebGL.UserBuildSettings has no codeOptimization");
            property.SetValue(null, Enum.Parse(property.PropertyType, value));
            var now = property.GetValue(null).ToString();
            Require(now == value, "WebGL code optimization " + value);
            return now;
        }

        /// <summary>Copies the linker's assemblies of the build just made to <paramref name="target"/>; returns where
        /// they came from: the ManagedStripped folder under Library/Bee/artifacts written last (the build just made).
        /// Fails when there is none: the post-build check could not tell what the player holds.</summary>
        private static string CopyStrippedAssemblies(string target)
        {
            var source = Directory.Exists(BeeArtifacts)
                ? Directory.GetDirectories(BeeArtifacts, "ManagedStripped", SearchOption.AllDirectories)
                    .Where(d => Directory.GetFiles(d, "*.dll").Length > 0)
                    .OrderByDescending(Directory.GetLastWriteTimeUtc)
                    .FirstOrDefault()
                : null;
            if (source == null)
            {
                throw new InvalidOperationException("no ManagedStripped folder with assemblies under " + BeeArtifacts
                                                    + " after the WebGL build");
            }

            Directory.CreateDirectory(target);
            foreach (var dll in Directory.GetFiles(source, "*.dll")) File.Copy(dll, Path.Combine(target, Path.GetFileName(dll)), true);
            return source.Replace('\\', '/');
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

        /// <summary>
        /// Captures Unity Editor log messages (and BuildReport error messages on failure) to a file when
        /// <c>-regressionBuildLog</c> is passed (#328). Flushes on every message so an abrupt crash keeps earlier lines,
        /// and disposes before <see cref="EditorApplication.Exit"/>.
        /// </summary>
        private sealed class BuildLogCapture : IDisposable
        {
            private readonly object _gate = new object();
            private StreamWriter _writer;

            private BuildLogCapture(string path)
            {
                var dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                _writer = new StreamWriter(path, false, new UTF8Encoding(false)) { AutoFlush = true };
                Application.logMessageReceivedThreaded += OnLog;
            }

            public static BuildLogCapture Start(string logArg, string outputDir)
            {
                if (string.IsNullOrEmpty(logArg)) return null;
                string path;
                if (Path.IsPathRooted(logArg))
                {
                    path = Path.GetFullPath(logArg);
                }
                else
                {
                    if (string.IsNullOrEmpty(outputDir)) return null;
                    path = Path.GetFullPath(Path.Combine(outputDir, logArg));
                }

                return new BuildLogCapture(path);
            }

            public void WriteReportErrors(BuildReport report)
            {
                if (report == null || report.steps == null) return;
                lock (_gate)
                {
                    if (_writer == null) return;
                    foreach (var step in report.steps)
                    {
                        if (step.messages == null) continue;
                        foreach (var message in step.messages)
                        {
                            if (message.type != LogType.Error
                                && message.type != LogType.Exception
                                && message.type != LogType.Assert)
                            {
                                continue;
                            }

                            _writer.WriteLine("[BuildReport:" + message.type + "] " + message.content);
                        }
                    }
                }
            }

            private void OnLog(string condition, string stackTrace, LogType type)
            {
                lock (_gate)
                {
                    if (_writer == null) return;
                    _writer.WriteLine("[" + type + "] " + condition);
                    if (!string.IsNullOrEmpty(stackTrace)
                        && (type == LogType.Error || type == LogType.Exception || type == LogType.Assert))
                    {
                        _writer.WriteLine(stackTrace.TrimEnd());
                    }
                }
            }

            public void Dispose()
            {
                Application.logMessageReceivedThreaded -= OnLog;
                lock (_gate)
                {
                    if (_writer == null) return;
                    _writer.Dispose();
                    _writer = null;
                }
            }
        }
    }
}
