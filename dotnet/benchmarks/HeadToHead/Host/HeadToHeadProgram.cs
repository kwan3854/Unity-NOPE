using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using Cysharp.Threading.Tasks;
using NOPE.Regression;
using NOPE.Regression.Harness;

namespace NOPE.HeadToHead
{
    /// <summary>
    /// The entry point of the head-to-head host. Two commands of its own, every other one the regression host's:
    ///
    ///   inspect --variant V --out F   what each measured assembly is: name, version, file hash, DebuggableAttribute
    ///   probe   --variant V --out F   the thread-affinity probes of the variant (Scenarios/Common/Affinity.cs)
    ///   list | verify | mixed | isolated ...   NOPE.Regression.Program (../../Regression/Host/Program.cs)
    /// </summary>
    public static class HeadToHeadProgram
    {
        /// <summary>The exit code of a process that refuses to report (as the players': Player/Runtime/PlayerMain.cs).</summary>
        public const int ExitRefused = 3;

        /// <summary>The library under test in the CFE variant.</summary>
        public const string CfeAssembly = "CSharpFunctionalExtensions";

        public static int Main(string[] args)
        {
            if (args.Length == 0 || (args[0] != "inspect" && args[0] != "probe")) return Program.Main(args);
            try
            {
                if (Variant.IsJitOptimizerDisabled(typeof(HeadToHeadProgram).Assembly))
                {
                    throw new InvalidOperationException("the host was compiled without optimization; build it in Release");
                }

                var options = Options.Parse(args, 1);
                return args[0] == "inspect" ? Inspect(options) : Probe(options);
            }
            catch (InvalidOperationException e)
            {
                Console.Error.WriteLine("NOPE.HeadToHead: " + e.Message);
                return 1;
            }
        }

        // ---- inspect

        /// <summary>
        /// Loads the variant, runs each scenario once so that every assembly it uses is loaded, and describes each measured
        /// assembly: the variant (the library's rows, and for H2HNope the NOPE sources), the harness, this host, UniTask
        /// and CFE. Refuses (exit 3, with the reasons in the file) when one of them was compiled without optimization or
        /// carries no DebuggableAttribute (P-13, failing closed); tools/headtohead.py checks the file again, and compares
        /// the versions and hashes with the pinned packages.
        /// </summary>
        private static int Inspect(Options options)
        {
            var variant = Variant.Load(options.Get("variant"));
            foreach (var c in variant.Cases) c.Run();

            var measured = new List<Assembly> { variant.Assembly, typeof(Variant).Assembly, typeof(HeadToHeadProgram).Assembly, typeof(UniTask).Assembly };
            var cfe = Loaded(CfeAssembly);
            if (cfe != null) measured.Add(cfe);

            var refusals = new List<string>();
            var w = RawResult.Begin("inspect", RuntimeEnvironment.Write);
            RawResult.Describe(w, options.Find("role", variant.Name.ToLowerInvariant()), variant);
            w.Value("expected_cfe_version", Metadata(typeof(HeadToHeadProgram).Assembly, "HeadToHeadCfeVersion") ?? "");
            w.BeginArray("assemblies");
            foreach (var assembly in measured)
            {
                var why = RawResult.Unoptimized(assembly);
                if (why != null) refusals.Add(why);
                var name = assembly.GetName();
                w.BeginObject()
                    .Value("name", name.Name)
                    .Value("version", name.Version == null ? "" : name.Version.ToString())
                    .Value("informational_version", Informational(assembly))
                    .Value("file", Path.GetFileName(assembly.Location))
                    .Value("sha256", Sha256(assembly.Location))
                    .Value("debuggable", RawResult.DebuggingModes(assembly) ?? "")
                    .Value("optimized", why == null)
                    .EndObject();
            }

            w.EndArray();
            w.BeginArray("refusals");
            foreach (var r in refusals) w.Value(null, r);
            w.EndArray();
            variant.RequireAlone();
            Save(w, options.Get("out"));
            foreach (var r in refusals) Console.Error.WriteLine("NOPE.HeadToHead refuses to report: " + r);
            return refusals.Count == 0 ? 0 : ExitRefused;
        }

        private static Assembly Loaded(string name)
        {
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (assembly.GetName().Name == name) return assembly;
            }

            return null;
        }

        private static string Informational(Assembly assembly)
        {
            var attribute = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>();
            return attribute == null ? "" : attribute.InformationalVersion;
        }

        private static string Metadata(Assembly assembly, string key)
        {
            foreach (var attribute in assembly.GetCustomAttributes<AssemblyMetadataAttribute>())
            {
                if (attribute.Key == key) return attribute.Value;
            }

            return null;
        }

        private static string Sha256(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return "";
            using (var stream = File.OpenRead(path))
            using (var sha = SHA256.Create())
            {
                return Convert.ToHexString(sha.ComputeHash(stream)).ToLowerInvariant();
            }
        }

        // ---- probe

        /// <summary>Runs the variant's thread-affinity probes (NOPE.HeadToHead.Probes.Run) and writes one row per probe.</summary>
        private static int Probe(Options options)
        {
            var variant = Variant.Load(options.Get("variant"));
            var type = variant.Assembly.GetType("NOPE.HeadToHead.Probes")
                       ?? throw new InvalidOperationException(variant.Assembly.GetName().Name + " has no NOPE.HeadToHead.Probes");
            var run = type.GetMethod("Run", BindingFlags.Public | BindingFlags.Static, null, Type.EmptyTypes, null)
                      ?? throw new InvalidOperationException("NOPE.HeadToHead.Probes has no public static Run()");
            var lines = (string[])run.Invoke(null, null);

            var w = RawResult.Begin("probe", RuntimeEnvironment.Write);
            RawResult.Describe(w, options.Find("role", variant.Name.ToLowerInvariant()), variant);
            w.BeginArray("rows");
            foreach (var line in lines)
            {
                var f = line.Split('\t');
                if (f.Length != 5) throw new InvalidOperationException("a probe line has " + f.Length + " fields, not 5: " + line);
                w.BeginObject()
                    .Value("id", f[0])
                    .Value("source", f[1])
                    .Value("code", f[2])
                    .Value("off_main", long.Parse(f[3], System.Globalization.CultureInfo.InvariantCulture))
                    .Value("trials", long.Parse(f[4], System.Globalization.CultureInfo.InvariantCulture))
                    .EndObject();
                Console.WriteLine(string.Join("\t", f));
            }

            w.EndArray();
            variant.RequireAlone();
            Save(w, options.Get("out"));
            return 0;
        }

        private static void Save(JsonWriter w, string path)
        {
            var text = RawResult.End(w);
            var dir = Path.GetDirectoryName(Path.GetFullPath(path));
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(path, text);
        }
    }
}
