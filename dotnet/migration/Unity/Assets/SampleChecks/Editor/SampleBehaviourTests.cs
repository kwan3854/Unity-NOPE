// Runs the Basics sample (#108): it must print what the comments of PurchaseExamples.Run show. EditorUniTask runs the
// Async with UniTask sample, in the configuration that compiles it.
using NOPE.Samples.Basics;
using NUnit.Framework;

namespace NOPE.Migration.SampleChecks
{
    public sealed class SampleBehaviourTests
    {
        [Test]
        public void Basics_PrintsWhatItsCommentsShow()
        {
            Assert.That(PurchaseExamples.Run(), Is.EqualTo(new[]
            {
                "Bought: 40 gold left",
                "Not bought: there is no item 'shield'",
                "Not bought: your level is too low",
                "Not bought: you need 20 more gold",
                "Affordable for 10 gold",
                "Not affordable",
            }));
        }
    }
}
