#if !UNITY_5_3_OR_NEWER
using System;
#endif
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
#if !UNITY_5_3_OR_NEWER

        /// <summary>
        /// Data-driven regression guard for #170 (#163): CoreCLR keeps <c>RuntimeType.m_cache</c> behind a weak
        /// handle, so without a strong reference to a type's reflected <c>MemberInfo</c>, a Gen 0 or Gen 2 GC
        /// evicts <c>EnumInfo</c>, <c>ActivatorCache</c> and <c>MemberInfoCache&lt;RuntimeFieldInfo&gt;</c> and
        /// charges their rebuild to the next call. Drives every measured case from the allocation catalogue
        /// through <see cref="AllocationCatalogueTests.InvokeAllFixtures"/> (preserving each fixture's setup and
        /// teardown): warms up, forces a blocking Gen 2 collection, then runs one
        /// <see cref="AllocAssert.MeasuredCalls"/>-call window with a forced Gen 0 collection at the midpoint and
        /// checks the exact per-framework baseline byte total.
        /// </summary>
        [Test]
        [Category("DotnetOnly")]
        public void AllocationCases_SurviveGarbageCollection()
        {
            var checkedCases = AllocationRun.CheckWithForcedGc(AllocationCatalogueTests.InvokeAllFixtures, out var failures);

            Assert.Greater(checkedCases, 0, "Expected at least one measured allocation case in the catalogue.");
            if (failures.Count > 0)
            {
                Assert.Fail(failures.Count + " of " + checkedCases + " allocation case(s) changed bytes after forced GC:"
                    + Environment.NewLine + string.Join(Environment.NewLine, failures));
            }
        }
#endif
    }
}
