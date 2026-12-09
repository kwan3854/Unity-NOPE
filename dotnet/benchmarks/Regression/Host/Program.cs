using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using NOPE.Regression.Harness;

namespace NOPE.Regression
{
    /// <summary>
    /// The CoreCLR host. Every command runs in a process of its own and writes one JSON file; tools/regression.py
    /// decides the processes, their order and the gates.
    ///
    ///   list     --variant V
    ///   verify   --variant V --role R --out F [--scenarios IDS | --except IDS]   checksums and exact bytes per operation
    ///   mixed    --variant V --role R --order catalogue|reversed --out F [--pass N] [--variant-order O] [--quick]
    ///            [--scenarios IDS | --except IDS]
    ///   isolated --case R=V [--case R=V] --out F --artifacts DIR [--quick]   BenchmarkDotNet, a process per case
    ///
    /// V is a variant (Baseline, Candidate: the suffix of NOPE.Regression.V); R is its role in the comparison
    /// (baseline or candidate). An A/A run gives both roles the same variant.
    /// </summary>
    public static class Program
    {
        public static int Main(string[] args)
        {
            if (args.Length == 0)
            {
                Console.Error.WriteLine("usage: NOPE.Regression list|verify|mixed|isolated [options]; see Program.cs");
                return 2;
            }

            try
            {
                var options = Options.Parse(args, 1);

                // Variant.Load checks the variant and the harness; the host's own code runs in every measurement too.
                if (Variant.IsJitOptimizerDisabled(typeof(Program).Assembly))
                {
                    throw new InvalidOperationException("the host was compiled without optimization; build it in Release");
                }

                switch (args[0])
                {
                    case "list":
                        foreach (var c in Variant.Load(options.Get("variant")).Cases)
                        {
                            Console.WriteLine(c.Id + "\t" + c.Kind + "\t" + c.OpsPerInvoke + "\t" + c.ZeroAllocation + "\t" + c.Name);
                        }

                        return 0;
                    case "verify":
                        return VerifyCommand.Run(options);
                    case "mixed":
                        return MixedCommand.Run(options);
                    case "isolated":
                        return IsolatedCommand.Run(options);
                    default:
                        Console.Error.WriteLine("unknown command " + args[0]);
                        return 2;
                }
            }
            catch (InvalidOperationException e)
            {
                Console.Error.WriteLine("NOPE.Regression: " + e.Message);
                return 1;
            }
        }
    }

    /// <summary>--name value pairs; --case may repeat.</summary>
    internal sealed class Options
    {
        private readonly Dictionary<string, List<string>> _values = new Dictionary<string, List<string>>();

        public static Options Parse(string[] args, int start)
        {
            var o = new Options();
            for (var i = start; i < args.Length; i++)
            {
                if (!args[i].StartsWith("--", StringComparison.Ordinal))
                {
                    throw new InvalidOperationException("unexpected argument " + args[i]);
                }

                var name = args[i].Substring(2);
                var value = i + 1 < args.Length && !args[i + 1].StartsWith("--", StringComparison.Ordinal) ? args[++i] : "true";
                if (!o._values.TryGetValue(name, out var list)) o._values[name] = list = new List<string>();
                list.Add(value);
            }

            return o;
        }

        public string Get(string name)
        {
            var value = Find(name);
            if (value == null) throw new InvalidOperationException("--" + name + " is required");
            return value;
        }

        public string Find(string name, string fallback = null)
        {
            return _values.TryGetValue(name, out var list) ? list[list.Count - 1] : fallback;
        }

        public IReadOnlyList<string> All(string name)
        {
            return _values.TryGetValue(name, out var list) ? list : (IReadOnlyList<string>)Array.Empty<string>();
        }

        public bool Flag(string name)
        {
            return Find(name) == "true";
        }

        public int Int(string name, int fallback)
        {
            var value = Find(name);
            return value == null ? fallback : int.Parse(value, CultureInfo.InvariantCulture);
        }
    }

    /// <summary>
    /// The scenarios a verify or mixed process runs: the variant's catalogue, in its order, with --scenarios IDS (only
    /// these) or --except IDS (all but these); IDS is a comma-separated list of ids the variant has. tools/regression.py
    /// runs the scenarios that only the candidate has (baseline.json `since`, #182) in a verify process of their own and
    /// in no mixed process: in the same process they would run before the shared scenarios' measurement, in the two
    /// warm-up sweeps or between the rounds, and change what those measure in the candidate alone (a seeded CI run showed
    /// X1's bytes go from 640 to 424 B/op when S5, which shares MapSafe, does not run before it).
    /// </summary>
    internal static class CaseSelection
    {
        public static List<ScenarioCase> Of(Variant variant, Options options)
        {
            var only = Ids(options, "scenarios", variant);
            var except = Ids(options, "except", variant);
            if (only != null && except != null) throw new InvalidOperationException("--scenarios and --except exclude each other");
            var cases = new List<ScenarioCase>();
            foreach (var c in variant.Cases)
            {
                if ((only == null || only.Contains(c.Id)) && (except == null || !except.Contains(c.Id))) cases.Add(c);
            }

            if (cases.Count == 0) throw new InvalidOperationException("the selection leaves no scenario of " + variant.Name + " to run");
            return cases;
        }

        private static HashSet<string> Ids(Options options, string name, Variant variant)
        {
            var value = options.Find(name);
            if (value == null) return null;
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var id in value.Split(','))
            {
                if (!ids.Add(id)) throw new InvalidOperationException("--" + name + " names " + id + " twice");
                var known = false;
                foreach (var c in variant.Cases) known |= c.Id == id;
                if (!known) throw new InvalidOperationException("--" + name + " names " + id + ", which " + variant.Name + " does not have");
            }

            return ids;
        }
    }

    /// <summary>The head of every result file: what ran, where, and on which runtime.</summary>
    internal static class ResultFile
    {
        public const int Schema = 1;

        public static JsonWriter Begin(string mode)
        {
            var w = new JsonWriter().BeginObject();
            w.Value("schema", Schema).Value("mode", mode);
            RuntimeEnvironment.Write(w);
            return w;
        }

        public static void Describe(JsonWriter w, string role, Variant variant)
        {
            w.Value("role", role).Value("variant", variant.Name).Value("source", variant.Source);
        }

        public static void Save(JsonWriter w, string path)
        {
            w.EndObject();
            var dir = Path.GetDirectoryName(Path.GetFullPath(path));
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(path, w + "\n");
        }

        public static void Case(JsonWriter w, ScenarioCase c)
        {
            w.Value("id", c.Id).Value("name", c.Name).Value("kind", c.Kind.ToString().ToLowerInvariant())
                .Value("ops", c.OpsPerInvoke);
            c.ZeroAllocation.WriteTo(w, "zero_allocation");
        }
    }
}
