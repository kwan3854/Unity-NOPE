using System;
using System.Runtime;
using System.Runtime.InteropServices;
using NOPE.Regression.Harness;

namespace NOPE.Regression
{
    /// <summary>The runtime half of the environment line (B-8); tools/regression.py adds the machine and the commits.</summary>
    internal static class RuntimeEnvironment
    {
        public static void Write(JsonWriter w)
        {
            w.BeginObject("runtime")
                .Value("name", "CoreCLR")
                .Value("description", RuntimeInformation.FrameworkDescription)
                .Value("framework", AppContext.TargetFrameworkName ?? "")
                .Value("os", RuntimeInformation.OSDescription)
                .Value("arch", RuntimeInformation.ProcessArchitecture.ToString())
                .Value("processors", Environment.ProcessorCount)
                .Value("gc", (GCSettings.IsServerGC ? "server" : "workstation") + ", " + GCSettings.LatencyMode)
                .Value("tiered_compilation", Setting("TieredCompilation"))
                .Value("tiered_pgo", Setting("TieredPGO"))
                .Value("ready_to_run", Setting("ReadyToRun"))
                .Value("configuration", "Release")
                .EndObject();
        }

        /// <summary>
        /// The runtime setting <paramref name="name"/> as the environment gives it: DOTNET_name, which the runtime reads
        /// first, else the older COMPlus_name (#186); "default" when neither is set.
        /// </summary>
        private static string Setting(string name)
        {
            var value = Environment.GetEnvironmentVariable("DOTNET_" + name);
            if (string.IsNullOrEmpty(value)) value = Environment.GetEnvironmentVariable("COMPlus_" + name);
            return string.IsNullOrEmpty(value) ? "default" : value;
        }
    }
}
