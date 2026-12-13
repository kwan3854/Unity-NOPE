using Cysharp.Threading.Tasks;
using UnityEngine;

namespace NOPE.Samples.AsyncUniTask
{
    /// <summary>
    /// Add this component to a GameObject and enter Play Mode. The first lookup downloads two profiles; the second finds
    /// both in the cache and completes in the same frame. Destroying the object cancels a download in progress: the
    /// await then throws <c>OperationCanceledException</c>, which UniTask does not log for an <c>async UniTaskVoid</c>.
    /// </summary>
    public sealed class AsyncSample : MonoBehaviour
    {
        [SerializeField] private int playerId = 7;
        [SerializeField] private int minLevel = 5;
        [SerializeField] private int latencyMilliseconds = 500;

        private async UniTaskVoid Start()
        {
            var service = new ProfileService(latencyMilliseconds);
            for (var lookup = 1; lookup <= 2; lookup++)
            {
                var startFrame = Time.frameCount;
                var leader = await ProfileExamples.LeaderNameAsync(service, playerId, minLevel, destroyCancellationToken);
                Debug.Log("Lookup " + lookup + ", " + (Time.frameCount - startFrame) + " frame(s): "
                          + ProfileExamples.Describe(leader), this);
            }
        }
    }
}
