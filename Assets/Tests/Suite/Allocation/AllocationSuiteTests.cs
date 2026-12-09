using NOPE.TestKit;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Allocation
{
    /// <summary>
    /// What the whole allocation suite rests on, checked on every runtime. Not an <see cref="AllocationFixture"/>:
    /// these tests declare no case, so the catalogue does not run them when it collects the cases.
    /// </summary>
    public sealed class AllocationSuiteTests
    {
        private static object _sink;

        /// <summary>
        /// The positive control. Where a runtime records no allocation (a non-development player), this test and
        /// every other test of the suite fail with the canary's message; none of them passes.
        /// </summary>
        [Test]
        public void Measurement_DetectsAKnownAllocation()
        {
            AllocAssert.EnsureMeasurementWorks();
            AllocAssert.Allocates(() => _sink = new int[4], "new int[4]");
        }

        /// <summary>
        /// The numbers of the suite describe optimized code, so the code must be optimized: see
        /// <see cref="AllocationRun.UnoptimizedCode"/>. The one exception is a run that says it is not
        /// (<see cref="AllocationRun.DebugCodeDefine"/>), where the cases are skipped; there the code must be
        /// unoptimized, so that the define can never skip the cases of an optimized run.
        /// <see cref="AllocAssert.OptimizedCode"/> runs the canary first and throws when its two probes disagree.
        /// </summary>
        [Test]
        public void Measurement_RunsOnTheCodeTheRunDeclares()
        {
            if (AllocationRun.DeclaresDebugCode)
            {
                Assert.That(AllocAssert.OptimizedCode, Is.False, AllocationRun.OptimizedCodeInADebugRun);
            }
            else
            {
                Assert.That(AllocAssert.OptimizedCode, Is.True, AllocationRun.UnoptimizedCode);
            }
        }
    }
}
