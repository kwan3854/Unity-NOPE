#if UNITY_5_3_OR_NEWER
using NUnit.Framework;
using UnityEngine;

namespace NOPE.Tests.Suite.Allocation
{
    /// <summary>
    /// After the allocation tests of a Unity run: writes what they measured into the column of this runtime
    /// in docs/testing/allocation-baseline.md, when NOPE_ALLOCATION_BASELINE names the file.
    /// </summary>
    [SetUpFixture]
    public sealed class AllocationBaselineRecorder
    {
        /// <summary>"Unity 6000.0 Mono", "Unity 6000.0 IL2CPP", "Unity 7000.0 alpha CoreCLR": editor and player share a column.</summary>
        public static string Column
        {
            get
            {
                var parts = Application.unityVersion.Split('.');
                var name = "Unity " + parts[0] + "." + (parts.Length > 1 ? parts[1] : "0");
                var patch = parts.Length > 2 ? parts[2] : string.Empty;
                if (patch.IndexOf('a') >= 0) name += " alpha";
                else if (patch.IndexOf('b') >= 0) name += " beta";

                switch (AllocationRun.Unity)
                {
                    case On.Il2Cpp: return name + " IL2CPP";
                    case On.CoreClrEditor:
                    case On.CoreClrPlayer:
                        return name + " CoreCLR";
                    default: return name + " Mono";
                }
            }
        }

        [OneTimeTearDown]
        public void WriteTheColumnOfThisRuntime()
        {
            AllocationBaseline.Flush(Column);
        }
    }
}
#endif
