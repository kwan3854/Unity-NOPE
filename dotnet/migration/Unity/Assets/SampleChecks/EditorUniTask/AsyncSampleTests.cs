// Runs the Async with UniTask sample (#108), only in the configuration with UniTask and NOPE_UNITASK (the asmdef's
// define constraint). Every task here completes before the call returns, so the tests need no player loop: a cached
// profile, a failed check, a server error thrown before the download waits, and a token canceled before it starts.
// A download that waited would not finish during a test (a latency of one minute).
using System.Threading;
using Cysharp.Threading.Tasks;
using NOPE.Samples.AsyncUniTask;
using NUnit.Framework;

namespace NOPE.Migration.SampleChecks
{
    public sealed class AsyncSampleTests
    {
        private const int OneMinute = 60000;

        private static ProfileService Cached(params Profile[] profiles)
        {
            var service = new ProfileService(OneMinute);
            foreach (var profile in profiles)
                service.Remember(profile);
            return service;
        }

        [Test]
        public void BothProfilesCached_ThePipelineHasSucceededWhenItReturns()
        {
            var service = Cached(new Profile(7, "Player 7", 7, 3), new Profile(3, "Player 3", 3, 1));
            var leader = ProfileExamples.LeaderNameAsync(service, 7, 5, CancellationToken.None);
            Assert.That(leader.Status, Is.EqualTo(UniTaskStatus.Succeeded));
            Assert.That(ProfileExamples.Describe(leader.GetAwaiter().GetResult()), Is.EqualTo("Party leader: Player 3"));
        }

        [Test]
        public void ALevelBelowTheMinimum_IsAFailure_AndTheLeaderIsNotLoaded()
        {
            var service = Cached(new Profile(7, "Player 7", 7, 3)); // loading the leader would wait a minute
            var leader = ProfileExamples.LeaderNameAsync(service, 7, 8, CancellationToken.None);
            Assert.That(leader.Status, Is.EqualTo(UniTaskStatus.Succeeded));
            Assert.That(ProfileExamples.Describe(leader.GetAwaiter().GetResult()), Is.EqualTo("No party leader: LevelTooLow"));
        }

        [Test]
        public void AServerError_IsAFailure()
        {
            var leader = ProfileExamples.LeaderNameAsync(Cached(), -1, 0, CancellationToken.None);
            Assert.That(leader.Status, Is.EqualTo(UniTaskStatus.Succeeded));
            Assert.That(ProfileExamples.Describe(leader.GetAwaiter().GetResult()), Is.EqualTo("No party leader: ServerError"));
        }

        [Test]
        public void ACanceledDownload_CancelsThePipeline_InsteadOfFailingIt()
        {
            using var cancel = new CancellationTokenSource();
            cancel.Cancel();
            var leader = ProfileExamples.LeaderNameAsync(Cached(), 7, 0, cancel.Token);
            Assert.That(leader.Status, Is.EqualTo(UniTaskStatus.Canceled), "Result.Of with CatchPolicy.PropagateCancellation lets the cancellation leave");
        }
    }
}
