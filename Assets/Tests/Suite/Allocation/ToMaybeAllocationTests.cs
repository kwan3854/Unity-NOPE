#if NOPE_UNITASK
using NOPE.Runtime.Core.Maybe;
using NUnit.Framework;
using static NOPE.Tests.Suite.Allocation.UniTaskAllocationInputs;

namespace NOPE.Tests.Suite.Allocation
{
    /// <summary>
    /// ToMaybe() of a UniTask&lt;(bool IsCanceled, T Result)&gt; (#106). The method exists for UniTask only, so its
    /// cases are not in MaybeUniTaskAllocationTests and PendingUniTaskAllocationTests, whose Awaitable twins
    /// dotnet/tools/FlavorTwins writes. Excluded from API scan, coverage, and mutation metrics by namespace
    /// NOPE.Tests.Suite.Allocation.
    /// </summary>
    public sealed class ToMaybeAllocationTests : AllocationFixture
    {
        [Test]
        public void ToMaybe_Allocation()
        {
            Check(Sections.UniTask,
                Member("MaybeUtilExtensions.ToMaybe(UniTask<ValueTuple<bool, T>>)")
                    .Zero("not canceled", () => Keep(Done(Completed((false, 1)).ToMaybe()))).AllocatesOnDebug()
                    .Zero("canceled", () => Keep(Done(Completed((true, 0)).ToMaybe()))).AllocatesOnDebug());
        }

#if !UNITY_5_3_OR_NEWER
        /// <summary>The pending path (#72, scope 3), as in PendingUniTaskAllocationTests: .NET only, where bytes are exact.</summary>
        [Test]
        [Category("DotnetOnly")]
        public void ToMaybe_PendingInput_Allocation()
        {
            Check(Sections.UniTaskPending,
                Member("(input: a pending UniTask<(bool IsCanceled, int Result)>)")
                    .Pending(96, "created, completed and read", () => { var task = Pend<(bool IsCanceled, int Result)>(); Complete((false, 1)); Keep(Done(task)); }),
                Member("MaybeUtilExtensions.ToMaybe(UniTask<ValueTuple<bool, T>>)")
                    .Pending(96, "a pending task, then not canceled", () => { var task = Pend<(bool IsCanceled, int Result)>().ToMaybe(); Complete((false, 1)); Keep(Done(task)); }));
        }
#endif
    }
}
#endif
