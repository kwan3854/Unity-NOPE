using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;

namespace NOPE.Regression.Harness
{
    /// <summary>
    /// One compiled variant: NOPE's runtime sources of one version and the scenario catalogue, in one assembly
    /// named NOPE.Regression.&lt;Name&gt; (see Variants/Variant.targets).
    ///
    /// A process loads exactly one variant. Two variants never share a process, so neither JIT state (tiering,
    /// dynamic PGO profiles, call counting) nor the GC heap of one variant can warm the other:
    /// <see cref="RequireAlone"/> checks it at the end of every run.
    /// </summary>
    public sealed class Variant
    {
        public const string AssemblyPrefix = "NOPE.Regression.";
        private const string HarnessAssembly = "NOPE.Regression.Harness";

        /// <summary>The Unity players' entry point (../Player): a host, like NOPE.Regression on CoreCLR, not a variant.</summary>
        public const string PlayerAssembly = "NOPE.Regression.Player";

        private Variant(string name, Assembly assembly, IReadOnlyList<ScenarioCase> cases)
        {
            Name = name;
            Assembly = assembly;
            Cases = cases;
            Source = Metadata(assembly, "NopeVariantSource") ?? "unknown";
        }

        /// <summary>The variant's name (Baseline, Candidate, ...): the suffix of its assembly name.</summary>
        public string Name { get; }

        public Assembly Assembly { get; }

        /// <summary>Which NOPE sources were compiled: "working tree", or the release tag and its commit.</summary>
        public string Source { get; }

        public IReadOnlyList<ScenarioCase> Cases { get; }

        /// <summary>
        /// Loads NOPE.Regression.&lt;name&gt; and creates its catalogue. Refuses the variant or the harness when its code
        /// was compiled without optimization: the numbers would describe the compiler setting, not the library (P-13).
        /// </summary>
        public static Variant Load(string name)
        {
            var assembly = Assembly.Load(new AssemblyName(AssemblyPrefix + name));
            foreach (var measured in new[] { assembly, typeof(Variant).Assembly })
            {
                if (IsJitOptimizerDisabled(measured))
                {
                    throw new InvalidOperationException(
                        measured.GetName().Name + " was compiled without optimization (DebuggableAttribute.IsJITOptimizerDisabled); "
                        + "build it in Release. Its numbers would not describe the library.");
                }
            }

            var attribute = assembly.GetCustomAttribute<ScenarioCatalogueAttribute>();
            if (attribute == null)
            {
                throw new InvalidOperationException(assembly.GetName().Name + " names no [assembly: ScenarioCatalogue(...)].");
            }

            var catalogue = (IScenarioCatalogue)Activator.CreateInstance(attribute.CatalogueType);
            return new Variant(name, assembly, catalogue.Create());
        }

        /// <summary>
        /// True when the C# compiler emitted the assembly without optimization. The check the player runs of
        /// phase 2 apply to the scripts under test as well.
        /// </summary>
        public static bool IsJitOptimizerDisabled(Assembly assembly)
        {
            var debuggable = assembly.GetCustomAttribute<DebuggableAttribute>();
            return debuggable != null && debuggable.IsJITOptimizerDisabled;
        }

        /// <summary>Throws when another variant assembly was loaded into this process.</summary>
        public void RequireAlone()
        {
            foreach (var loaded in AppDomain.CurrentDomain.GetAssemblies())
            {
                var loadedName = loaded.GetName().Name;
                if (loaded != Assembly
                    && loadedName.StartsWith(AssemblyPrefix, StringComparison.Ordinal)
                    && loadedName != HarnessAssembly
                    && loadedName != PlayerAssembly
                    && loadedName != "NOPE.Regression")
                {
                    throw new InvalidOperationException(
                        "Two variants in one process: " + Assembly.GetName().Name + " and " + loadedName
                        + ". Each variant must run in a process of its own.");
                }
            }
        }

        private static string Metadata(Assembly assembly, string key)
        {
            foreach (var attribute in assembly.GetCustomAttributes<AssemblyMetadataAttribute>())
            {
                if (attribute.Key == key) return attribute.Value;
            }

            return null;
        }
    }
}
