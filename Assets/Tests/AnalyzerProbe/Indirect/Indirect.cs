// Analyzer probe (#146): an assembly that references an assembly that uses NOPE, but not NOPE.Runtime
// itself. Whether Unity hands it the analyzer or not, the rules apply only where NOPE.Runtime is
// referenced: no line of this folder may appear in a Unity log with a NOPE rule, although the ruleset
// raises both rules to warnings.
using System;
using System.Threading.Tasks;
using NOPE.AnalyzerProbe.Raised;

namespace NOPE.AnalyzerProbe.Indirect
{
    public sealed class Indirect
    {
        public async Task<string> Swallowed()
        {
            try
            {
                await Task.Yield();
                return ProbeInfo.Name;
            }
            catch (Exception)
            {
                return "";
            }
        }
    }
}
