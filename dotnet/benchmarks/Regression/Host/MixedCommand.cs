using System;
using System.Collections.Generic;
using NOPE.Regression.Harness;

namespace NOPE.Regression
{
    /// <summary>
    /// Mixed call-site mode (B-4) for one variant in one process: every scenario except the exceptional one, in
    /// catalogue order or reversed. tools/regression.py runs it in the fixed, documented orders (both scenario orders,
    /// both variant orders) and computes the statistic; this process only measures.
    /// </summary>
    internal static class MixedCommand
    {
        public static int Run(Options options)
        {
            var variant = Variant.Load(options.Get("variant"));
            var role = options.Find("role", variant.Name.ToLowerInvariant());
            var order = options.Get("order");

            var cases = new List<ScenarioCase>();
            foreach (var c in CaseSelection.Of(variant, options))
            {
                if (c.Kind != ScenarioKind.Exceptional) cases.Add(c);
            }

            if (order == "reversed") cases.Reverse();
            else if (order != "catalogue") throw new InvalidOperationException("--order is catalogue or reversed, not " + order);

            var settings = new MixedSettings();
            if (options.Flag("quick"))
            {
                settings.WarmupMs = 60;
                settings.Rounds = 7;
                settings.RoundTargetMs = 4;
            }

            // For studying the runner; CI runs the defaults.
            settings.WarmupMs = options.Int("warmup-ms", (int)settings.WarmupMs);
            settings.PauseMs = options.Int("pause-ms", settings.PauseMs);
            settings.Rounds = options.Int("rounds", settings.Rounds);
            settings.RoundTargetMs = options.Int("round-ms", (int)settings.RoundTargetMs);

            var timings = MixedRunner.Run(cases, settings);
            variant.RequireAlone();

            var w = ResultFile.Begin("mixed");
            ResultFile.Describe(w, role, variant);
            w.Value("order", order)
                .Value("variant_order", options.Find("variant-order", ""))
                .Value("pass", options.Int("pass", 1))
                .Value("warmup_ms", settings.WarmupMs)
                .Value("pause_ms", settings.PauseMs)
                .Value("rounds", settings.Rounds)
                .Value("round_ms", settings.RoundTargetMs);
            w.BeginArray("rows");
            foreach (var t in timings)
            {
                w.BeginObject();
                ResultFile.Case(w, t.Case);
                w.Value("checksum", t.Checksum)
                    .Value("median_ns", t.MedianNs)
                    .Value("min_ns", t.MinNs)
                    .Value("p90_ns", t.P90Ns)
                    .Value("calls_per_round", t.InvocationsPerRound)
                    .EndObject();
            }

            w.EndArray();
            ResultFile.Save(w, options.Get("out"));
            Console.WriteLine(role + " " + order + ": " + timings.Count + " cases measured");
            return 0;
        }
    }
}
