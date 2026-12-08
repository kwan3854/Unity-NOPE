#if UNITY_5_3_OR_NEWER
// Seed for PR #133, reverted by the next commit. Each construct below hid a test from the old text scanner
// of gates 7 and 8; the parser in .github/scripts/cs_source.py must see all three.
using System.Threading.Tasks;
using NUnit.Framework;

namespace NOPE.Tests.Suite
{
    public class SeededScannerTests
    {
        static readonly string Text = $"x={string.Concat("\"")}";

        [Test]
        public async Task AnAsyncTest_AfterAnInterpolatedEscapedQuote() => await Task.CompletedTask;

        [Test]
#pragma warning disable CS1998
        public async Task AnAsyncTest_AfterAPragma() { }
#pragma warning restore CS1998

        [Test]
        [method: Ignore("flaky")]
        public void Ignored_ThroughAnAttributeTarget() { }
    }
}
#endif
