#if !UNITY_5_3_OR_NEWER
using System;
#if NOPE_JSONSERIALIZE_SUPPORT
using NOPE.Runtime.Core.Result;
#endif
using NOPE.Runtime.UnityKit;
#endif
using NOPE.TestKit;
using NUnit.Framework;
#if !UNITY_5_3_OR_NEWER && NOPE_JSONSERIALIZE_SUPPORT
using UnityEngine;
#endif

namespace NOPE.Tests.Suite.Allocation
{
    /// <summary>
    /// What the whole allocation suite rests on, checked on every runtime. Not an <see cref="AllocationFixture"/>:
    /// these tests declare no case, so the catalogue does not run them when it collects the cases.
    /// </summary>
    public sealed class AllocationSuiteTests
    {
        private static object _sink;
#if !UNITY_5_3_OR_NEWER
        private static readonly NopeError NotFound = new NopeError(NopeErrorKind.ProtocolError, "HTTP/1.1 404 Not Found", 404);
        private static readonly NopeError Offline = new NopeError(NopeErrorKind.ConnectionError, "offline");
#if NOPE_JSONSERIALIZE_SUPPORT
        private const string LevelJson = "{\"level\":5,\"score\":12}";
        private const string LevelJsonWithBom = "\uFEFF{\"level\":5,\"score\":12}";
        private static readonly AdapterAllocationTests.Counters CountersTarget = new AdapterAllocationTests.Counters();
        private static Result<AdapterAllocationTests.Counters, NopeError> _jsonResultSink;
#endif
#endif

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
        /// Regression guard for #170: CoreCLR keeps <c>RuntimeType.m_cache</c> behind a weak handle, so without a
        /// strong reference to each type's reflected fields, a Gen 0 or Gen 2 GC evicts <c>EnumInfo</c>,
        /// <c>ActivatorCache</c> and <c>MemberInfoCache&lt;RuntimeFieldInfo&gt;</c> and charges their rebuild to the
        /// next call. After the adapter allocation tests run, a forced Gen 0 and Gen 2 collection must leave the
        /// very next call (with no warm-up) at the exact steady-state byte count.
        /// </summary>
        [Test]
        [Category("DotnetOnly")]
        public void AdapterTypeCaches_SurviveGarbageCollection()
        {
            var adapters = new AdapterAllocationTests();
            adapters.NopeError_Allocation();

            AssertSurvivesGc("NopeError.ToString() [a response code]", 232, () => _sink = NotFound.ToString());
            AssertSurvivesGc("NopeError.ToString() [no response code]", 96, () => _sink = Offline.ToString());
#if NOPE_JSONSERIALIZE_SUPPORT
            adapters.NopeJson_Allocation();

            AssertSurvivesGc("(JsonUtility.FromJson(String, Type), called directly)", 736, () =>
            {
#pragma warning disable CA2263 // Prefer generic overload
                _sink = JsonUtility.FromJson(LevelJson, typeof(AdapterAllocationTests.Counters));
#pragma warning restore CA2263
            });
            AssertSurvivesGc("(JsonUtility.FromJsonOverwrite(String, Object), called directly)", 712, () => JsonUtility.FromJsonOverwrite(LevelJson, CountersTarget));
            AssertSurvivesGc("NopeJson.FromJson(String)", 736, () => _jsonResultSink = NopeJson.FromJson<AdapterAllocationTests.Counters>(LevelJson));
            AssertSurvivesGc("NopeJson.FromJson(String) [BOM]", 808, () => _jsonResultSink = NopeJson.FromJson<AdapterAllocationTests.Counters>(LevelJsonWithBom));
            AssertSurvivesGc("NopeJson.FromJsonOverwrite(String, T)", 712, () => _jsonResultSink = NopeJson.FromJsonOverwrite(LevelJson, CountersTarget));
#endif
        }

        private static void AssertSurvivesGc(string what, long expectedBytes, Action action)
        {
            // Warm up the lambda delegate and any one-time JIT cost before testing GC survival.
            action();

            GC.Collect(0, GCCollectionMode.Forced, blocking: true, compacting: true);
            AssertSingleCallBytes(what + " after Gen 0 GC", expectedBytes, action);

            GC.Collect(2, GCCollectionMode.Forced, blocking: true, compacting: true);
            AssertSingleCallBytes(what + " after Gen 2 GC", expectedBytes, action);
        }

        private static void AssertSingleCallBytes(string what, long expectedBytes, Action action)
        {
            var before = GC.GetAllocatedBytesForCurrentThread();
            action();
            var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.AreEqual(expectedBytes, allocated, what);
        }
#endif
    }
}
