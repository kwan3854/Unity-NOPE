// The `base` of the size builds (#86 phase 2b, tools/headtohead.py sizes-setup): the hand-written twins and the data of
// Common, and no library. Its catalogue is every family's hand-written rows, so its player runs the same smoke check as
// the others; what a library adds to the code size is a library build less this one. Nothing on CoreCLR compiles it:
// sizes-setup adds this folder to Common's files in place of a library's (README, "Code size").
using System.Collections.Generic;
using NOPE.Regression.Harness;

[assembly: ScenarioCatalogue(typeof(NOPE.HeadToHead.HandCatalogue))]

namespace NOPE.HeadToHead
{
    public sealed class HandCatalogue : IScenarioCatalogue, ILibraryRows
    {
        public IReadOnlyList<ScenarioCase> Create()
        {
            return CatalogueBuilder.Create(this);
        }

        /// <summary>No library rows: the catalogue builder adds the hand-written twins of every family itself.</summary>
        public void Add(string family, CatalogueBuilder rows)
        {
        }
    }

    /// <summary>The probes of the base: the hand-written twins only (Common/Affinity.cs).</summary>
    public static class Probes
    {
        public static List<ProbeSpec> Specs()
        {
            return Affinity.HandSpecs();
        }

        public static string[] Run()
        {
            return Specs().ConvertAll(Affinity.Probe).ToArray();
        }
    }
}
