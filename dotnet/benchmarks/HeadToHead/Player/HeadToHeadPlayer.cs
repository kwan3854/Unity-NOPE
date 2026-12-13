// The head-to-head players' own mode (#86 phase 2b), beside the regression suite's entry point (Regression/Player:
// verify and mixed), which tools/headtohead.py players-run starts too. players-setup copies this folder into the
// players' project (tools/players.py generate, extras), so it is in every head-to-head player and in no regression
// player.
//
//   <player> -batchmode -nographics -logFile <log> -headToHeadMode probe -headToHeadRole <role> -headToHeadOut <file>
//
// probe: the variant's thread-affinity probes (Scenarios/Common/Affinity.cs; NOPE.HeadToHead.Probes.Specs) on the
// player's real main thread. Each trial starts its pipeline in a frame, then frames run, with Unity's player loop and
// its SynchronizationContext, until the pipeline has completed (Affinity.OnMainThread): what a game's main thread does,
// where the CoreCLR host simulates it. The file has the CoreCLR host's probe format (Host/HeadToHeadProgram.cs), plus
// the main thread's SynchronizationContext. A player that refuses to report (the regression players' build facts: a
// development player, another backend than its build says) writes a file of mode "refused" and exits 3.
//
// adapters (#224): the size players of the configuration full (tools/headtohead.py stripped-measure) run NOPE's Unity
// adapters once each (Scenarios/Nope/NopeAdapters.cs, NOPE.HeadToHead.Adapters.Run: NopeJson, NopeWebRequest on
// UniTask and on Awaitable), frames running until each request has completed. Each check writes one line, its id and
// what it returned; tools/headtohead.py ADAPTER_CHECKS holds what each must return. A variant without that type (built
// without H2H_ADAPTERS) fails the run. Then NOPE.HeadToHead.Adapters.Allocation measures what a request allocates in
// the player, by hand and through each adapter (#164): the array "allocation", which tools/headtohead.py
// ADAPTER_ALLOCATION reads (advisory).
//
// A launch without -headToHeadMode does nothing here; a launch with it has no -regressionMode, so PlayerMain does
// nothing either.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Threading;
using NOPE.Regression.Harness;
using NOPE.Regression.Player;
using UnityEngine;

namespace NOPE.HeadToHead.Player
{
    public static class HeadToHeadPlayer
    {
        public const string ModeOption = "-headToHeadMode";
        public const string RoleOption = "-headToHeadRole";
        public const string OutOption = "-headToHeadOut";
        public const int ExitRefused = 3;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void OnLoad()
        {
            try
            {
                var args = Environment.GetCommandLineArgs();
                var mode = Arg(args, ModeOption);
                if (mode == null) return; // not this suite's mode: nothing to do
                if (mode == "probe") Probe(Required(args, RoleOption), Required(args, OutOption));
                else if (mode == "adapters") Adapters(Required(args, RoleOption), Required(args, OutOption));
                else throw new InvalidOperationException(ModeOption + " is probe or adapters, not " + mode);
            }
            catch (Exception e)
            {
                Fail(e);
            }
        }

        /// <summary>
        /// The variant of this build, or null after writing a file of mode "refused" and quitting with 3: a player that
        /// refuses to report (the regression players' build facts) or whose variant cannot be loaded.
        /// </summary>
        private static Variant Load(string role, string output, out Action<JsonWriter> runtime)
        {
            var build = BuildFacts.Read();
            var refusals = new List<string>(build.Problems());
            Variant variant = null;
            if (refusals.Count == 0)
            {
                try
                {
                    variant = Variant.Load(build.Get("variant"));
                }
                catch (Exception e)
                {
                    refusals.Add("the variant " + build.Get("variant") + " of this build cannot be loaded: " + e.Message);
                }
            }

            var measured = new List<Assembly> { typeof(Variant).Assembly, typeof(BuildFacts).Assembly, typeof(HeadToHeadPlayer).Assembly };
            if (variant != null) measured.Insert(0, variant.Assembly);
            runtime = w => PlayerEnvironment.Write(w, build, measured);
            if (refusals.Count == 0) return variant;

            var r = RawResult.Begin("refused", runtime);
            r.Value("role", role).Value("variant", build.Get("variant"));
            r.BeginArray("reasons");
            foreach (var reason in refusals) r.Value(null, reason);
            r.EndArray();
            Save(output, RawResult.End(r));
            Debug.LogError("NOPE.HeadToHead.Player refuses to report: " + string.Join("; ", refusals));
            Application.Quit(ExitRefused);
            return null;
        }

        /// <summary>Runs work one step per frame, with Unity's player loop, then done(frames); quits with 0, or with 1.</summary>
        private static void Drive(string what, IEnumerator work, Action<long> done)
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            var host = new GameObject("NOPE.HeadToHead.Player (" + what + ")").AddComponent<Host>();
            UnityEngine.Object.DontDestroyOnLoad(host.gameObject);
            host.StartCoroutine(host.Drive(work, done));
        }

        private static void Probe(string role, string output)
        {
            var variant = Load(role, output, out var runtime);
            if (variant == null) return;

            var specs = Method(variant.Assembly, "NOPE.HeadToHead.Probes", "Specs").Invoke(null, null);
            var lines = new List<string>();
            var work = (IEnumerator)Method(variant.Assembly, "NOPE.HeadToHead.Affinity", "OnMainThread").Invoke(null, new[] { specs, lines });
            var context = SynchronizationContext.Current;
            var mainThread = Environment.CurrentManagedThreadId;

            Drive("probe", work, frames =>
            {
                var w = RawResult.Begin("probe", runtime);
                RawResult.Describe(w, role, variant);
                w.Value("main_thread", "the player's main thread (frames run while a trial waits)")
                    .Value("main_thread_context", context == null ? "none" : context.GetType().FullName)
                    .Value("main_thread_id", mainThread)
                    .Value("frames", frames);
                w.BeginArray("rows");
                foreach (var line in lines)
                {
                    var f = line.Split('\t');
                    if (f.Length != 5) throw new InvalidOperationException("a probe line has " + f.Length + " fields, not 5: " + line);
                    w.BeginObject()
                        .Value("id", f[0])
                        .Value("source", f[1])
                        .Value("code", f[2])
                        .Value("off_main", long.Parse(f[3], CultureInfo.InvariantCulture))
                        .Value("trials", long.Parse(f[4], CultureInfo.InvariantCulture))
                        .EndObject();
                    Console.WriteLine(role + "\t" + line);
                }

                w.EndArray();
                variant.RequireAlone();
                Save(output, RawResult.End(w));
            });
        }

        private static void Adapters(string role, string output)
        {
            var variant = Load(role, output, out var runtime);
            if (variant == null) return;

            var lines = new List<string>();
            var allocation = new List<string>();
            var checks = (IEnumerator)Method(variant.Assembly, "NOPE.HeadToHead.Adapters", "Run").Invoke(null, new object[] { lines });
            var measures = (IEnumerator)Method(variant.Assembly, "NOPE.HeadToHead.Adapters", "Allocation").Invoke(null, new object[] { allocation });
            Drive("adapters", Then(checks, measures), frames =>
            {
                var w = RawResult.Begin("adapters", runtime);
                RawResult.Describe(w, role, variant);
                w.Value("frames", frames);
                Lines(w, "rows", role, lines);
                Lines(w, "allocation", role, allocation);
                variant.RequireAlone();
                Save(output, RawResult.End(w));
            });
        }

        /// <summary>Writes "id<TAB>value" lines as an array of {id, value}, and each to the console.</summary>
        private static void Lines(JsonWriter w, string name, string role, List<string> lines)
        {
            w.BeginArray(name);
            foreach (var line in lines)
            {
                var tab = line.IndexOf('\t');
                if (tab < 0) throw new InvalidOperationException("an adapters line has no tab: " + line);
                w.BeginObject().Value("id", line.Substring(0, tab)).Value("value", line.Substring(tab + 1)).EndObject();
                Console.WriteLine(role + "\t" + line);
            }

            w.EndArray();
        }

        /// <summary>first, then second, one step per frame as Drive takes it.</summary>
        private static IEnumerator Then(IEnumerator first, IEnumerator second)
        {
            while (first.MoveNext()) yield return first.Current;
            while (second.MoveNext()) yield return second.Current;
        }

        private static MethodInfo Method(Assembly assembly, string type, string name)
        {
            var t = assembly.GetType(type) ?? throw new InvalidOperationException(assembly.GetName().Name + " has no " + type);
            return t.GetMethod(name, BindingFlags.Public | BindingFlags.Static)
                   ?? throw new InvalidOperationException(type + " has no public static " + name);
        }

        /// <summary>Runs the probes one step per frame; writes the file when they end, then quits (0), or quits with 1.</summary>
        private sealed class Host : MonoBehaviour
        {
            internal IEnumerator Drive(IEnumerator work, Action<long> done)
            {
                long frames = 0;
                while (true)
                {
                    bool more;
                    try
                    {
                        more = work.MoveNext();
                    }
                    catch (Exception e)
                    {
                        Fail(e);
                        yield break;
                    }

                    if (!more) break;
                    frames++;
                    yield return work.Current;
                }

                try
                {
                    done(frames);
                }
                catch (Exception e)
                {
                    Fail(e);
                    yield break;
                }

                Application.Quit(0);
            }
        }

        private static void Fail(Exception e)
        {
            Debug.LogError("NOPE.HeadToHead.Player: " + e);
            Console.Error.WriteLine("NOPE.HeadToHead.Player: " + e.Message);
            Application.Quit(1);
        }

        private static void Save(string path, string text)
        {
            var dir = Path.GetDirectoryName(Path.GetFullPath(path));
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(path, text);
        }

        /// <summary>The value after the option <paramref name="name"/>, or null; an option given last has no value.</summary>
        private static string Arg(string[] args, string name)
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
