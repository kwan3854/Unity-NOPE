using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using NOPE.Regression.Harness;
using UnityEngine;
using UnityEngine.Scripting;

namespace NOPE.Regression.Player
{
    /// <summary>
    /// What the Editor script wrote into the player when it built it (StreamingAssets/regression-build.txt, key=value
    /// lines): the player configuration, the variant, the scripting backend and, for IL2CPP, the compiler configuration
    /// and code generation. The player checks what it can observe against it, and refuses to report when they differ.
    /// </summary>
    public sealed class BuildFacts
    {
        public const string FileName = "regression-build.txt";

        private readonly Dictionary<string, string> _values = new Dictionary<string, string>();
        private readonly List<string> _problems = new List<string>();

        public static BuildFacts Read()
        {
            var facts = new BuildFacts();
            var path = Path.Combine(Application.streamingAssetsPath, FileName);
#if UNITY_WEBGL && !UNITY_EDITOR
            // A WebGL player's StreamingAssets is a URL: the page fetched the file before it started the player.
            var text = WebGLHost.BuildFacts();
            if (text == null)
            {
                facts._problems.Add(path + " is missing: this player was not built by RegressionPlayerBuild");
                return facts;
            }

            var lines = text.Replace("\r\n", "\n").Split('\n');
#else
            if (!File.Exists(path))
            {
                facts._problems.Add(path + " is missing: this player was not built by RegressionPlayerBuild");
                return facts;
            }

            var lines = File.ReadAllLines(path);
#endif
            foreach (var line in lines)
            {
                var eq = line.IndexOf('=');
                if (eq > 0) facts._values[line.Substring(0, eq)] = line.Substring(eq + 1);
            }

            foreach (var key in new[] { "config", "variant", "scripting_backend", "configuration", "unity_version" })
            {
                if (string.IsNullOrEmpty(facts.Get(key))) facts._problems.Add(FileName + " has no " + key);
            }

            var backend = PlayerEnvironment.Backend();
            if (facts.Get("scripting_backend") != null && facts.Get("scripting_backend") != backend)
            {
                facts._problems.Add("the build says " + facts.Get("scripting_backend") + ", but this player runs " + backend);
            }

            if (facts.Get("unity_version") != null && facts.Get("unity_version") != Application.unityVersion)
            {
                facts._problems.Add("the build says Unity " + facts.Get("unity_version") + ", but this player is " + Application.unityVersion);
            }

            if (Debug.isDebugBuild)
            {
                facts._problems.Add("this is a development player: the measured configuration is a release (non-development) player");
            }

            return facts;
        }

        /// <summary>The value of <paramref name="key"/>, or null.</summary>
        public string Get(string key)
        {
            return _values.TryGetValue(key, out var value) && value.Length > 0 ? value : null;
        }

        public IEnumerable<string> Problems()
        {
            return _problems;
        }
    }

    /// <summary>The runtime object of the players' result files: the Unity half of the environment line (B-8).</summary>
    public static class PlayerEnvironment
    {
        /// <summary>The scripting backend this player runs: IL2CPP, Mono or CoreCLR (Unity 7).</summary>
        public static string Backend()
        {
#if ENABLE_IL2CPP
            return "IL2CPP";
#else
            // Mono.Runtime exists in Mono's class library only (IL2CPP is decided above).
            return Type.GetType("Mono.Runtime") != null ? "Mono" : "CoreCLR";
#endif
        }

        /// <summary>What the player was told about the machine. A browser may tell a WebGL player neither the processor
        /// nor the system (#214); the runner records the machine's own (players-run's environment.json, machine).</summary>
        private static string Given(string value)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return string.IsNullOrEmpty(value) ? "not given by the browser" : value;
#else
            return value;
#endif
        }

        public static void Write(JsonWriter w, BuildFacts build, IEnumerable<Assembly> measured)
        {
            var backend = Backend();
            w.BeginObject("runtime")
                .Value("name", backend)
                .Value("description", RuntimeInformation.FrameworkDescription)
                .Value("framework", "Unity " + Application.unityVersion + " " + backend + " player")
                .Value("os", Given(SystemInfo.operatingSystem))
                .Value("arch", RuntimeInformation.ProcessArchitecture.ToString())
                .Value("processors", SystemInfo.processorCount)
                .Value("cpu", Given(SystemInfo.processorType))
                .Value("gc", GarbageCollector.isIncremental ? "incremental" : "stop-the-world")
                // Release or Master: the IL2CPP compiler configuration (B-8), Release for Mono and CoreCLR players.
                .Value("configuration", build.Get("configuration"))
                .Value("unity_version", Application.unityVersion)
                .Value("scripting_backend", backend)
                .Value("player_config", build.Get("config"))
                .Value("il2cpp_compiler_configuration", build.Get("il2cpp_compiler_configuration"))
                .Value("il2cpp_code_generation", build.Get("il2cpp_code_generation"))
                .Value("managed_stripping", build.Get("managed_stripping"))
                .Value("editor_code_optimization", build.Get("editor_code_optimization"))
                .Value("development_build", Debug.isDebugBuild);
            w.BeginObject("assemblies");
            foreach (var assembly in measured)
            {
                w.Value(assembly.GetName().Name, RawResult.DebuggingModes(assembly) ?? "no DebuggableAttribute");
            }

            w.EndObject();
            w.EndObject();
        }
    }
}
