using PriorArt.Common;

return await Runner.RunAsync("DotNext 6.16.0 (Result<T>, Result<T, Enum>, Optional<T>)",
    Tasks.LoadProfileAsync, Tasks.ClaimDailyRewardAsync, Tasks.GetVolume);
