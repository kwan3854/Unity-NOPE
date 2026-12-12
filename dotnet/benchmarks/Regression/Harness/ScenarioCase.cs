using System;
using System.Collections.Generic;

namespace NOPE.Regression.Harness
{
    /// <summary>How a scenario is reported.</summary>
    public enum ScenarioKind
    {
        /// <summary>A synchronous pipeline.</summary>
        Sync,

        /// <summary>An asynchronous pipeline, driven to completion synchronously.</summary>
        Async,

        /// <summary>
        /// A path whose cost is an exception. Reported in a table of its own and left out of the mixed
        /// call-site runs: the cost of throwing swamps everything else (docs/design/07-benchmark-methodology.md, B-1).
        /// </summary>
        Exceptional,
    }

    /// <summary>
    /// One scenario of the catalogue: a pipeline a game would write, run over a fixed data set. One call of
    /// <see cref="Run"/> executes the pipeline <see cref="OpsPerInvoke"/> times and returns a checksum, which must
    /// be the same for every variant and every call.
    /// </summary>
    public sealed class ScenarioCase
    {
        public ScenarioCase(string id, string name, ScenarioKind kind, int opsPerInvoke, ZeroAllocation zeroAllocation, Func<int> run)
        {
            Id = id;
            Name = name;
            Kind = kind;
            OpsPerInvoke = opsPerInvoke;
            ZeroAllocation = zeroAllocation;
            Run = run;
        }

        /// <summary>Stable identifier (S1.100, M2.class, ...). Results, gates and baseline.json refer to it.</summary>
        public string Id { get; }

        /// <summary>What the scenario does, for the tables.</summary>
        public string Name { get; }

        public ScenarioKind Kind { get; }

        /// <summary>Pipeline executions per call of <see cref="Run"/>; times and bytes are reported per execution.</summary>
        public int OpsPerInvoke { get; }

        /// <summary>
        /// Where the scenario must allocate exactly 0 bytes (every framework, none, or the frameworks listed); any byte
        /// there fails the allocation gate. It must equal the scenario's zero_allocation in baseline.json.
        /// </summary>
        public ZeroAllocation ZeroAllocation { get; }

        /// <summary>Executes the pipeline <see cref="OpsPerInvoke"/> times and returns the checksum.</summary>
        public Func<int> Run { get; }
    }

    /// <summary>The scenarios of one variant, in catalogue order.</summary>
    public interface IScenarioCatalogue
    {
        IReadOnlyList<ScenarioCase> Create();
    }

    /// <summary>Names the <see cref="IScenarioCatalogue"/> of a variant assembly.</summary>
    [AttributeUsage(AttributeTargets.Assembly)]
    public sealed class ScenarioCatalogueAttribute : Attribute
    {
        public ScenarioCatalogueAttribute(Type catalogueType)
        {
            CatalogueType = catalogueType;
        }

        public Type CatalogueType { get; }
    }
}
