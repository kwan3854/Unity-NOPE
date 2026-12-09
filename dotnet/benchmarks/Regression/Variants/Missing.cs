// Compiled instead of NOPE's sources and the catalogue when a variant's sources are not on disk (Variant.targets):
// the baseline before `python3 tools/regression.py fetch-baseline`. NOPE.sln still builds; running the variant fails.
using System;
using System.Collections.Generic;
using NOPE.Regression.Harness;

[assembly: ScenarioCatalogue(typeof(NOPE.Regression.Variants.MissingSources))]

namespace NOPE.Regression.Variants
{
    public sealed class MissingSources : IScenarioCatalogue
    {
        public IReadOnlyList<ScenarioCase> Create()
        {
            throw new InvalidOperationException(
                "This variant was built without its NOPE sources. For the baseline run "
                + "`python3 dotnet/benchmarks/Regression/tools/regression.py fetch-baseline`, then build again.");
        }
    }
}
