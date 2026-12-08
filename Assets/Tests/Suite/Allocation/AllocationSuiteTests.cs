using NOPE.TestKit;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Allocation
{
    /// <summary>What the whole allocation suite rests on, checked on every runtime.</summary>
    public sealed class AllocationSuiteTests : AllocationFixture
    {
        /// <summary>
        /// The positive control. Where a runtime records no allocation (a non-development player), this test and
        /// every other test of the suite fail with the canary's message; none of them passes.
        /// </summary>
        [Test]
        public void Measurement_DetectsAKnownAllocation()
        {
            AllocAssert.EnsureMeasurementWorks();
            AllocAssert.Allocates(() => Keep(new int[4]), "new int[4]");
        }

        /// <summary>
        /// The numbers of the suite describe optimized code; see <see cref="AllocationRun.UnoptimizedCode"/>.
        /// The canary comes first: where nothing is recorded, unoptimized code would look optimized.
        /// </summary>
        [Test]
        public void Measurement_RunsOnOptimizedCode()
        {
            AllocAssert.EnsureMeasurementWorks();
            Assert.That(AllocAssert.OptimizedCode, Is.True, AllocationRun.UnoptimizedCode);
        }
    }
}
