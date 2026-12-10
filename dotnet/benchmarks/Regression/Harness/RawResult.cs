using System;
using System.Collections.Generic;
using System.Reflection;

namespace NOPE.Regression.Harness
{
    /// <summary>
    /// The raw result file every host writes, one per process: the CoreCLR host (../Host) and the Unity players
    /// (../Player). One writer, so that a mixed-mode file has the same keys in the same order wherever it was
    /// measured, and tools/regression.py reads them with one reader (README, "Tables").
    ///
    /// A file is one JSON object: schema, mode, the host's runtime object, then what the mode writes.
    /// </summary>
    public static class RawResult
    {
        public const int Schema = 1;

        /// <summary>Opens a result file of <paramref name="mode"/>; <paramref name="runtime"/> writes the host's runtime object.</summary>
        public static JsonWriter Begin(string mode, Action<JsonWriter> runtime)
        {
            var w = new JsonWriter().BeginObject();
            w.Value("schema", Schema).Value("mode", mode);
            runtime(w);
            return w;
        }

        /// <summary>Which variant ran, in which role of the comparison.</summary>
        public static void Describe(JsonWriter w, string role, Variant variant)
        {
            w.Value("role", role).Value("variant", variant.Name).Value("source", variant.Source);
        }

        /// <summary>
        /// The variant's whole catalogue, in its order, whatever the process ran (a verify file's "catalogue"):
        /// tools/regression.py compares it with baseline.json's, which also places the scenarios that run apart
        /// (`since`, #186), and refuses a verify file without it. The CoreCLR host and the players write it alike.
        /// </summary>
        public static void Catalogue(JsonWriter w, Variant variant)
        {
            w.BeginArray("catalogue");
            foreach (var c in variant.Cases) w.Value(null, c.Id);
            w.EndArray();
        }

        /// <summary>The catalogue fields of a row.</summary>
        public static void Case(JsonWriter w, ScenarioCase c)
        {
            w.Value("id", c.Id).Value("name", c.Name).Value("kind", c.Kind.ToString().ToLowerInvariant())
                .Value("ops", c.OpsPerInvoke);
            c.ZeroAllocation.WriteTo(w, "zero_allocation");
        }

        /// <summary>The body of a mixed-mode file (B-4): the process's place in the documented plan, the settings, a row per case.</summary>
        public static void Mixed(JsonWriter w, string order, string variantOrder, int pass, MixedSettings settings, IReadOnlyList<Timing> timings)
        {
            w.Value("order", order)
                .Value("variant_order", variantOrder)
                .Value("pass", pass)
                .Value("warmup_ms", settings.WarmupMs)
                .Value("pause_ms", settings.PauseMs)
                .Value("rounds", settings.Rounds)
                .Value("round_ms", settings.RoundTargetMs);
            w.BeginArray("rows");
            foreach (var t in timings)
            {
                w.BeginObject();
                Case(w, t.Case);
                w.Value("checksum", t.Checksum)
                    .Value("median_ns", t.MedianNs)
                    .Value("min_ns", t.MinNs)
                    .Value("p90_ns", t.P90Ns)
                    .Value("calls_per_round", t.InvocationsPerRound)
                    .EndObject();
            }

            w.EndArray();
        }

        /// <summary>Closes the file and returns its text.</summary>
        public static string End(JsonWriter w)
        {
            w.EndObject();
            return w + "\n";
        }

        /// <summary>
        /// The <c>DebuggableAttribute</c> of an assembly as text ("IgnoreSymbolStoreSequencePoints" when the C# compiler
        /// optimized it), or null when the assembly carries none. The C# compiler emits the attribute in both modes, so a
        /// missing one means that the build removed it and the check below cannot see how the code was compiled.
        /// </summary>
        public static string DebuggingModes(Assembly assembly)
        {
            var debuggable = assembly.GetCustomAttribute<System.Diagnostics.DebuggableAttribute>();
            return debuggable == null ? null : debuggable.DebuggingFlags.ToString();
        }

        /// <summary>
        /// Why the code of <paramref name="assembly"/> cannot be measured, or null when it was compiled with optimization.
        /// Fails closed: an assembly without the attribute is refused, since nothing then says it is optimized (P-13).
        /// </summary>
        public static string Unoptimized(Assembly assembly)
        {
            var name = assembly.GetName().Name;
            var modes = DebuggingModes(assembly);
            if (modes == null)
            {
                return name + " carries no DebuggableAttribute, so whether it was optimized cannot be seen";
            }

            return Variant.IsJitOptimizerDisabled(assembly)
                ? name + " was compiled without optimization (DebuggableAttribute: " + modes + ")"
                : null;
        }
    }
}
