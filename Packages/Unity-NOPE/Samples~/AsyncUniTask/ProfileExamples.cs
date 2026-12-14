// NOPE's async pipelines with UniTask, written to stay cheap:
// - Synchronous steps take synchronous callbacks. When the task before them has already succeeded (a cache hit), they
//   run at once, without an await (NOPE's fast path), and the whole pipeline allocates nothing.
// - The CancellationToken, like any other context, goes in as the state, so the static lambdas capture nothing.
// - A cancellation stays a cancellation: ProfileService.LoadAsync lets it leave (CatchPolicy.PropagateCancellation)
//   instead of turning it into a failure.
using System.Threading;
using Cysharp.Threading.Tasks;
using NOPE.Runtime.Core.Result;

namespace NOPE.Samples.AsyncUniTask
{
    public static class ProfileExamples
    {
        /// <summary>
        /// The name of a player's party leader, if the player has reached <paramref name="minLevel"/>. Two loads, each
        /// from the cache or the server; the token cancels whichever is running.
        /// </summary>
        public static UniTask<Result<string, ProfileError>> LeaderNameAsync(
            ProfileService service, int playerId, int minLevel, CancellationToken ct)
        {
            return service.LoadAsync(playerId, ct)
                // A synchronous check with a state, on the task.
                .Ensure(minLevel, static (player, min) => player.Level >= min, ProfileError.LevelTooLow)
                // An async step that needs the service and the token: both go in as one state, a tuple.
                .Bind((service, ct), static (player, s) => s.service.LoadAsync(player.LeaderId, s.ct))
                .Map(static leader => leader.Name);
        }

        public static string Describe(Result<string, ProfileError> leader)
        {
            return leader.Match(
                static name => "Party leader: " + name,
                static error => "No party leader: " + error);
        }
    }
}
