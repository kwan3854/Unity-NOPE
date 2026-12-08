// The candidate that Burst is expected to reject, isolated in its own assembly (see BurstCandidates.cs).
using NOPE.Runtime.Core.Result;
using Unity.Burst;

namespace PositioningBench
{
    [BurstCompile]
    public static class DelegateCandidate
    {
        // 4. NOPE's shipped combinators take System.Func delegates.
        [BurstCompile(CompileSynchronously = true)]
        public static int DelegateMap(int x)
        {
            Result<int, GameError> r = Result<int, GameError>.Success(x);
            Result<int, GameError> mapped = r.Map(v => v + 1);
            int managed = 0;
            BurstCandidates.MarkManaged(ref managed);
            return managed + (mapped.IsSuccess ? mapped.Value : -1);
        }
    }
}
