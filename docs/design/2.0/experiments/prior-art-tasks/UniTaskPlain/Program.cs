using PriorArt.Common;

return await Runner.RunAsync("UniTask 2.5.11 (plain async UniTask<T>, SuppressCancellationThrow -> (bool, T))",
    Tasks.LoadProfileAsync, Tasks.ClaimDailyRewardAsync, Tasks.GetVolume);
