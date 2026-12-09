// Analyzer probe (#146): an assembly that does not reference NOPE.Runtime. Its ruleset raises the NOPE
// rules to warnings, and the code has the shape of both rules, but the analyzer must not reach it: no
// line of this folder may appear in a Unity log with a NOPE rule.
using System;
using System.Threading.Tasks;

namespace NOPE.AnalyzerProbe.Unrelated
{
    public readonly struct Result<T, E>
    {
    }

    public sealed class Unrelated
    {
        private static Result<int, string> Save() => default;

        public void Ignored()
        {
            Save();
        }

        public async Task Swallowed()
        {
            try
            {
                await Task.Yield();
            }
            catch (Exception)
            {
            }
        }
    }
}
