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
                if (mode != "probe") throw new InvalidOperationException(ModeOption + " is probe, not " + mode);
                Probe(Required(args, RoleOption), Required(args, OutOption));
            }
            catch (Exception e)
            {
                Fail(e);
            }
        }

        private static void Probe(string role, string output)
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
            void Runtime(JsonWriter w) => PlayerEnvironment.Write(w, build, measured);

            if (refusals.Count > 0)
            {
                var w = RawResult.Begin("refused", Runtime);
                w.Value("role", role).Value("variant", build.Get("variant"));
                w.BeginArray("reasons");
                foreach (var r in refusals) w.Value(null, r);
                w.EndArray();
                Save(output, RawResult.End(w));
                Debug.LogError("NOPE.HeadToHead.Player refuses to report: " + string.Join("; ", refusals));
                Application.Quit(ExitRefused);
                return;
            }

            var specs = Method(variant.Assembly, "NOPE.HeadToHead.Probes", "Specs").Invoke(null, null);
            var lines = new List<string>();
            var work = (IEnumerator)Method(variant.Assembly, "NOPE.HeadToHead.Affinity", "OnMainThread").Invoke(null, new[] { specs, lines });
            var context = SynchronizationContext.Current;
            var mainThread = Environment.CurrentManagedThreadId;

            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            var host = new GameObject("NOPE.HeadToHead.Player (probe)").AddComponent<Host>();
            UnityEngine.Object.DontDestroyOnLoad(host.gameObject);
            host.StartCoroutine(host.Drive(work, frames =>
            {
                var w = RawResult.Begin("probe", Runtime);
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
            }));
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
