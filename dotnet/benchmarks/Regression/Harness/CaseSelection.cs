using System;
using System.Collections.Generic;

namespace NOPE.Regression.Harness
{
    /// <summary>
    /// The scenarios a verify or mixed process runs: the variant's catalogue, in its order, with only the scenarios of
    /// one list, or all but those of another; a list is a comma-separated list of ids the variant has. The CoreCLR host
    /// (--scenarios, --except) and the Unity players (-regressionScenarios, -regressionExcept) share it (#189).
    ///
    /// tools/regression.py and tools/players.py run the scenarios that only the candidate has (baseline.json `since`,
    /// #182) in a verify process of their own and in no mixed process: in the same process they would run before the
    /// shared scenarios' measurement, in the two warm-up sweeps or between the rounds, and change what those measure in
    /// the candidate alone (a seeded CI run showed X1's bytes go from 640 to 424 B/op when S5, which shares MapSafe, does
    /// not run before it).
    /// </summary>
    public static class CaseSelection
    {
        /// <summary>
        /// The variant's cases that <paramref name="only"/> and <paramref name="except"/> select (null: no such option).
        /// The option names go into the messages. Throws when both are given, when a list names an id twice or one the
        /// variant does not have, and when nothing is left to run.
        /// </summary>
        public static List<ScenarioCase> Of(Variant variant, string only, string except, string onlyOption, string exceptOption)
        {
            return Of(variant.Cases, variant.Name, only, except, onlyOption, exceptOption);
        }

        /// <summary>The same for a catalogue <paramref name="cases"/> of the variant <paramref name="variantName"/>.</summary>
        public static List<ScenarioCase> Of(IReadOnlyList<ScenarioCase> cases, string variantName, string only, string except,
            string onlyOption, string exceptOption)
        {
            var onlyIds = Ids(only, onlyOption, cases, variantName);
            var exceptIds = Ids(except, exceptOption, cases, variantName);
            if (onlyIds != null && exceptIds != null)
            {
                throw new InvalidOperationException(onlyOption + " and " + exceptOption + " exclude each other");
            }

            var selected = new List<ScenarioCase>();
            foreach (var c in cases)
            {
                if ((onlyIds == null || onlyIds.Contains(c.Id)) && (exceptIds == null || !exceptIds.Contains(c.Id))) selected.Add(c);
            }

            if (selected.Count == 0) throw new InvalidOperationException("the selection leaves no scenario of " + variantName + " to run");
            return selected;
        }

        private static HashSet<string> Ids(string value, string option, IReadOnlyList<ScenarioCase> cases, string variantName)
        {
            if (value == null) return null;
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var id in value.Split(','))
            {
                if (!ids.Add(id)) throw new InvalidOperationException(option + " names " + id + " twice");
                var known = false;
                foreach (var c in cases) known |= c.Id == id;
                if (!known) throw new InvalidOperationException(option + " names " + id + ", which " + variantName + " does not have");
            }

            return ids;
        }
    }
}
