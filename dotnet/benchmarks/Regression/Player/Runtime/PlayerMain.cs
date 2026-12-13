// The entry point of the regression benchmark players (#97, phase 2): the Unity counterpart of ../Host, the CoreCLR
// host. tools/players.py generates the Unity project around it, the Editor script (../Editor) builds one player per
// variant, and tools/players.py starts the players in the documented orders (B-4) and reads what they write.
//
//   <player> -batchmode -nographics -logFile <log> -regressionMode verify -regressionRole <role> -regressionOut <file>
//            [-regressionScenarios IDS | -regressionExcept IDS]
//   <player> -batchmode -nographics -logFile <log> -regressionMode mixed  -regressionRole <role> -regressionOut <file>
//            -regressionOrder catalogue|reversed -regressionVariantOrder <order> -regressionPass <n> [-regressionQuick]
//            [-regressionScenarios IDS | -regressionExcept IDS]
//   either one also takes [-regressionFrames <operations per frame>]: the frame-sliced mode (FrameSliced.cs, #202),
//   in which the player loop runs between slices of work, as in a game; without it every pass runs in one frame.
//
// -regressionScenarios runs only the scenarios IDS names, -regressionExcept all but those (a comma-separated list of ids
// the variant has; Harness/CaseSelection.cs, which the CoreCLR host's --scenarios and --except use too). tools/players.py
// runs the scenarios that only the candidate has (baseline.json `since`, #182) apart, as tools/regression.py does on
// CoreCLR: in a verify process of their own (-regressionScenarios), and in no other process (-regressionExcept, #189).
//
// A launch without -regressionMode does nothing. An option that takes a value (all but -regressionQuick) given as the
// last argument fails the launch (exit 1), so -regressionExcept with no ids does not run the whole catalogue. Every
// launch measures one variant, the one the player was built with (a player holds exactly one), and writes one file
// in the raw format of the CoreCLR host (Harness/RawResult.cs).
//
// Before anything is measured the player refuses to report (exit 3, a file of mode "refused") when what it runs is
// not what the build says, or when the code under test was compiled without optimization (P-13: a Unity 7 player
// built from a batch-mode Editor without -releaseCodeOptimization ran these scenarios 3-19x slower). The code under
// test is the variant, the harness, this assembly, UniTask, and every assembly the variant names in an
// [assembly: AssemblyMetadata("NopeMeasuredAssembly", name)] (#86: a library the variant runs, such as
// CSharpFunctionalExtensions); the regression suite's variants name none.
//
// A WebGL player (#214, the head-to-head suite's) has no command line, no file system the runner can read and no process
// to exit: it reads the same options from the page that runs it, hands it the file's text and tells it the exit code
// (WebGLHost.cs). Only a WebGL player compiles that path.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using NOPE.Regression.Harness;
using UnityEngine;

namespace NOPE.Regression.Player
{
    public static class PlayerMain
    {
        public const int ExitRefused = 3;

        /// <summary>The selection of a verify or mixed process (tools/players.py passes them; Harness/CaseSelection.cs).</summary>
        public const string ScenariosOption = "-regressionScenarios";

        public const string ExceptOption = "-regressionExcept";

        /// <summary>The frame-sliced mode: at most this many operations per frame (FrameSliced.cs).</summary>
        public const string FramesOption = "-regressionFrames";

        /// <summary>The key of the variant's AssemblyMetadata that names another assembly it measures.</summary>
        public const string MeasuredAssemblyKey = "NopeMeasuredAssembly";

        /// <summary>Run's code for a frame-sliced pass, which quits the player itself when its last frame is done.</summary>
        private const int Deferred = int.MinValue;

        /// <summary>The assembly that holds UniTask, whose code A1 to A4 run.</summary>
        private const string UniTaskAssembly = "UniTask";

        private static int s_sink;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void OnLoad()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            var args = WebGLHost.Args();
#else
            var args = Environment.GetCommandLineArgs();
#endif
            int code;
            try
            {
                var mode = Arg(args, "-regressionMode");
                if (mode == null) return; // a normal launch: nothing to do
                code = Run(mode, args);
            }
            catch (Exception e)
            {
                Debug.LogError("NOPE.Regression.Player: " + e);
                Console.Error.WriteLine("NOPE.Regression.Player: " + e.Message);
                code = 1;
            }

            if (code != Deferred) Quit(code);
        }

        /// <summary>Ends the player with <paramref name="code"/>: Application.Quit, or in a WebGL player the page's
        /// exit (WebGLHost.cs), as a browser has no process to quit.</summary>
        internal static void Quit(int code)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            WebGLHost.Exit(code);
#else
            Application.Quit(code);
#endif
        }

        private static int Run(string mode, string[] args)
        {
            var output = Required(args, "-regressionOut");
            var role = Required(args, "-regressionRole");
            var build = BuildFacts.Read();
            var variantName = build.Get("variant");
            var refusals = new List<string>(build.Problems());

            Variant variant = null;
            Assembly variantAssembly = null;
            try
            {
                // Variant.Load refuses an unoptimized variant or harness itself; the checks below say which one, and also
                // look at this assembly and UniTask.
                variantAssembly = Assembly.Load(new AssemblyName(Variant.AssemblyPrefix + variantName));
            }
            catch (Exception e)
            {
                refusals.Add("the variant " + variantName + " of this build cannot be loaded: " + e.Message);
            }

            var measured = new List<Assembly> { typeof(Variant).Assembly, typeof(PlayerMain).Assembly };
            if (variantAssembly != null) measured.Insert(0, variantAssembly);
            var uniTask = Find(UniTaskAssembly);
            if (uniTask == null) refusals.Add("the player has no " + UniTaskAssembly + " assembly (A1 to A4 run its code)");
            else measured.Add(uniTask);
            if (variantAssembly != null)
            {
                foreach (var name in MeasuredByVariant(variantAssembly))
                {
                    var other = Load(name, out var why);
                    if (other == null) refusals.Add("the variant " + variantName + " measures " + name + ", which this player cannot load: " + why);
                    else if (!measured.Contains(other)) measured.Add(other);
                }
            }

            foreach (var assembly in measured)
            {
                var why = RawResult.Unoptimized(assembly);
                if (why != null) refusals.Add(why + " (P-13: its numbers would describe the compiler setting, not the library)");
            }

            if (refusals.Count == 0)
            {
                variant = Variant.Load(variantName);
            }

            void Runtime(JsonWriter w) => PlayerEnvironment.Write(w, build, measured);

            if (refusals.Count > 0)
            {
                var w = RawResult.Begin("refused", Runtime);
                w.Value("role", role).Value("variant", variantName);
                w.BeginArray("reasons");
                foreach (var r in refusals) w.Value(null, r);
                w.EndArray();
                Save(output, RawResult.End(w));
                foreach (var r in refusals) Console.Error.WriteLine("NOPE.Regression.Player refuses to report: " + r);
                Debug.LogError("NOPE.Regression.Player refuses to report: " + string.Join("; ", refusals));
                return ExitRefused;
            }

            var frames = Frames(args);
            switch (mode)
            {
                case "verify":
                    var selected = Selection(variant, args);
                    if (frames > 0)
                    {
                        var verified = new FrameSliced.VerifyResult();
                        FrameSliced.Start(FrameSliced.Verify(variant, role, selected, Runtime, frames, AllocOps,
                            AllocOpsExceptional, verified), () => verified.Text, text => Save(output, text));
                        return Deferred;
                    }

                    Save(output, Verify(variant, role, selected, Runtime));
                    return 0;
                case "mixed" when frames > 0:
                    var cases = MixedCases(variant, args);
                    var settings = Settings(args);
                    var timed = new FrameSliced.MixedResult();
                    FrameSliced.Start(FrameSliced.Mixed(cases, settings, frames, timed),
                        () => MixedText(variant, role, args, Runtime, settings, timed.Timings, frames),
                        text => Save(output, text));
                    return Deferred;
                case "mixed":
                    Save(output, Mixed(variant, role, args, Runtime));
                    return 0;
                default:
                    throw new InvalidOperationException("-regressionMode is verify or mixed, not " + mode);
            }
        }

        /// <summary>The operations per frame of -regressionFrames, or 0 when the option is not given.</summary>
        private static int Frames(string[] args)
        {
            var text = Arg(args, FramesOption);
            if (text == null) return 0;
            if (!int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var ops) || ops < 1)
            {
                throw new InvalidOperationException(FramesOption + " takes a number of operations per frame (1 or more), not " + text);
            }

            return ops;
        }

        /// <summary>The assemblies the variant names in its AssemblyMetadata(NopeMeasuredAssembly, name).</summary>
        private static List<string> MeasuredByVariant(Assembly variantAssembly)
        {
            var names = new List<string>();
            foreach (var m in variantAssembly.GetCustomAttributes<AssemblyMetadataAttribute>())
            {
                if (m.Key == MeasuredAssemblyKey && !string.IsNullOrEmpty(m.Value) && !names.Contains(m.Value)) names.Add(m.Value);
            }

            return names;
        }

        private static Assembly Load(string name, out string why)
        {
            why = null;
            var loaded = Find(name);
            if (loaded != null) return loaded;
            try
            {
                return Assembly.Load(new AssemblyName(name));
            }
            catch (Exception e)
            {
                why = e.Message;
                return null;
            }
        }

        // ---- verify: checksums, and allocation from collection counts and heap growth (B-6)

        /// <summary>Pipeline executions per allocation measurement (exceptional scenarios: fewer, a throw costs microseconds).</summary>
        private const int AllocOps = 256000;
        private const int AllocOpsExceptional = 6400;

        private static string Verify(Variant variant, string role, List<ScenarioCase> cases, Action<JsonWriter> runtime)
        {
            var checksums = new int[cases.Count];
            for (var i = 0; i < cases.Count; i++)
            {
                checksums[i] = cases[i].Run();
                Spin(cases[i], 100);
            }

            for (var i = 0; i < cases.Count; i++) Spin(cases[i], 50);

            var w = RawResult.Begin("verify", runtime);
            RawResult.Describe(w, role, variant);
            // The variant's whole catalogue, whatever the selection ran, as the CoreCLR host writes it (#186): the report
            // compares it with baseline.json's, which also places the scenarios that run apart (`since`).
            RawResult.Catalogue(w, variant);
            w.Value("allocation", "collection count and heap growth (GC.GetTotalMemory) over a fixed number of operations (B-6)");
            w.BeginArray("rows");
            for (var i = 0; i < cases.Count; i++)
            {
                var c = cases[i];
                var calls = Math.Max(1, (c.Kind == ScenarioKind.Exceptional ? AllocOpsExceptional : AllocOps) / c.OpsPerInvoke);
                Allocation(c, calls, out var collections, out var growth);
                Allocation(c, calls, out var collectionsAgain, out var growthAgain);
                var after = c.Run();

                w.BeginObject();
                RawResult.Case(w, c);
                w.Value("checksum", checksums[i])
                    .Value("checksum_stable", after == checksums[i])
                    .Value("alloc_calls", calls)
                    .Value("alloc_collections", collections)
                    .Value("alloc_heap_growth_bytes", growth)
                    .Value("alloc_collections_again", collectionsAgain)
                    .Value("alloc_heap_growth_bytes_again", growthAgain)
                    .EndObject();
                Console.WriteLine(role + "\t" + c.Id + "\tchecksum " + checksums[i] + "\tcollections " + collections
                                  + "\theap growth " + growth.ToString(CultureInfo.InvariantCulture) + " B");
            }

            w.EndArray();
            variant.RequireAlone();
            return RawResult.End(w);
        }

        /// <summary>
        /// Unity's Boehm collector has no usable per-thread allocation counter (B-6: it reads 0 in players, and aborts an
        /// IL2CPP player on 6000.0.85f2), so allocation shows as collections and heap growth over <paramref name="calls"/>
        /// calls, after a full collection. Heap growth comes in blocks: a figure of a few KB over 256,000 operations is a
        /// block the runtime itself took, not an allocation per operation. Advisory: the exact gates stay on CoreCLR.
        /// </summary>
        private static void Allocation(ScenarioCase c, int calls, out int collections, out long growth)
        {
            for (var k = 0; k < 16; k++) s_sink = c.Run();
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            var collections0 = GC.CollectionCount(0);
            var heap0 = GC.GetTotalMemory(false);
            for (var k = 0; k < calls; k++) s_sink = c.Run();
            var heap1 = GC.GetTotalMemory(false);
            collections = GC.CollectionCount(0) - collections0;
            growth = heap1 - heap0;
        }

        private static void Spin(ScenarioCase c, int milliseconds)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            do
            {
                s_sink = c.Run();
            }
            while (sw.ElapsedMilliseconds < milliseconds);
        }

        // ---- mixed: B-4, the same runner and settings as on CoreCLR

        private static string Mixed(Variant variant, string role, string[] args, Action<JsonWriter> runtime)
        {
            var cases = MixedCases(variant, args);
            var settings = Settings(args);
            var timings = MixedRunner.Run(cases, settings);
            return MixedText(variant, role, args, runtime, settings, timings, 0);
        }

        /// <summary>The timed cases of a mixed process in the run's order (exceptional scenarios have no time, B-1).</summary>
        private static List<ScenarioCase> MixedCases(Variant variant, string[] args)
        {
            var order = Required(args, "-regressionOrder");
            var cases = new List<ScenarioCase>();
            foreach (var c in Selection(variant, args))
            {
                if (c.Kind != ScenarioKind.Exceptional) cases.Add(c);
            }

            if (order == "reversed") cases.Reverse();
            else if (order != "catalogue") throw new InvalidOperationException("-regressionOrder is catalogue or reversed, not " + order);
            return cases;
        }

        private static MixedSettings Settings(string[] args)
        {
            var settings = new MixedSettings();
            if (Array.IndexOf(args, "-regressionQuick") >= 0)
            {
                settings.WarmupMs = 60;
                settings.Rounds = 7;
                settings.RoundTargetMs = 4;
            }

            return settings;
        }

        /// <summary>The mixed file; frames: the operations per frame of a frame-sliced process, 0 for the tight loop.</summary>
        private static string MixedText(Variant variant, string role, string[] args, Action<JsonWriter> runtime,
            MixedSettings settings, List<Timing> timings, int frames)
        {
            variant.RequireAlone();
            var order = Required(args, "-regressionOrder");
            var pass = int.Parse(Arg(args, "-regressionPass") ?? "1", CultureInfo.InvariantCulture);
            var w = RawResult.Begin("mixed", runtime);
            RawResult.Describe(w, role, variant);
            RawResult.Mixed(w, order, Arg(args, "-regressionVariantOrder") ?? "", pass, settings, timings);
            if (frames > 0) w.Value("frame_slice_ops", frames);
            Console.WriteLine(role + " " + order + ": " + timings.Count + " cases measured" + (frames > 0 ? " (frame-sliced)" : ""));
            return RawResult.End(w);
        }

        // ---- helpers

        private static List<ScenarioCase> Selection(Variant variant, string[] args)
        {
            return CaseSelection.Of(variant, Arg(args, ScenariosOption), Arg(args, ExceptOption), ScenariosOption, ExceptOption);
        }

        private static Assembly Find(string name)
        {
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (assembly.GetName().Name == name) return assembly;
            }

            return null;
        }

        private static void Save(string path, string text)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            WebGLHost.Save(path, text);
#else
            var dir = Path.GetDirectoryName(Path.GetFullPath(path));
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(path, text);
#endif
        }

        /// <summary>The value that follows the option <paramref name="name"/>, or null when the option is not given. An
        /// option given as the last argument has no value, and fails the launch.</summary>
        internal static string Arg(string[] args, string name)
        {
            for (var i = 0; i < args.Length; i++)
            {
                if (args[i] != name) continue;
                if (i == args.Length - 1) throw new InvalidOperationException(name + " requires a value");
                return args[i + 1];
            }

            return null;
        }

        private static string Required(string[] args, string name)
        {
            return Arg(args, name) ?? throw new InvalidOperationException(name + " is required");
        }
    }
}
